// The PTO engine in JavaScript: hours of paid time off earned per paycheck and per year, from a yearly allowance or an
// accrual per hour worked, and the balance after so many paychecks, stopping at a cap (computePto). Mirror of
// src/Pay.Core/PtoCalculator.cs; both are checked against data/test-vectors/pto.json. Paychecks and weeks in a year
// come from the year's tax data (payPeriods, IRS Publication 15-T), inlined in the page by the server.
import { roundHalfUp } from './paycheck.js';

const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

/**
 * input: { method, amount, unit, hoursPerDay, earn, per, hoursPerWeek, frequency, balance, cap, paychecks, rate } as
 * typed. method 'hours' is an accrual per hour worked, anything else a yearly allowance; unit 'days' is days, anything
 * else hours; an unknown frequency counts as weekly.
 */
export function computePto(input, data) {
  const day = nonNegative(input.hoursPerDay);
  const periods = data.payPeriods[FREQUENCIES.includes(input.frequency) ? input.frequency : 'weekly'];
  const weeks = data.payPeriods.weekly;
  const trace = [];
  let worked = null;
  let yearly;
  if (input.method === 'hours') {
    const per = nonNegative(input.per);
    worked = nonNegative(input.hoursPerWeek) * weeks;
    yearly = per > 0 ? worked * nonNegative(input.earn) / per : 0;
    trace.push({ id: 'pto.hoursWorked', amount: worked, source: 'p15t' });
    trace.push({ id: 'pto.earnedHours', amount: yearly, source: null });
  } else {
    const allowance = nonNegative(input.amount);
    yearly = input.unit === 'days' ? allowance * day : allowance;
    trace.push({ id: 'pto.allowanceHours', amount: yearly, source: null });
  }
  const perPaycheck = yearly / periods;
  trace.push({ id: 'pto.perPaycheck', amount: perPaycheck, source: 'p15t' });

  const n = Math.floor(nonNegative(input.paychecks));
  const start = nonNegative(input.balance);
  const cap = nonNegative(input.cap);
  const uncapped = perPaycheck * n;
  let accrued = uncapped;
  let capped = false;
  let paychecksToCap = null;
  if (cap > 0) {
    accrued = Math.max(0, Math.min(uncapped, cap - start));
    capped = accrued < uncapped;
    // The small allowance keeps an exact whole number of paychecks from rounding up in binary.
    if (start < cap && perPaycheck > 0) paychecksToCap = Math.ceil((cap - start) / perPaycheck - 1e-9);
  }
  const balance = start + accrued;
  trace.push({ id: 'pto.accrued', amount: accrued, source: null });
  trace.push({ id: 'pto.balance', amount: balance, source: null });

  const rate = nonNegative(input.rate);
  const value = roundHalfUp(balance * rate, 2);
  const yearlyValue = roundHalfUp(yearly * rate, 2);
  if (rate > 0) trace.push({ id: 'pto.value', amount: value, source: null });

  return {
    hoursWorkedPerYear: worked,
    yearlyHours: yearly,
    perPaycheck,
    paychecksPerYear: periods,
    paychecks: n,
    startBalance: start,
    cap,
    accrued,
    balance,
    capped,
    paychecksToCap,
    yearlyDays: day > 0 ? yearly / day : null,
    balanceDays: day > 0 ? balance / day : null,
    value,
    yearlyValue,
    trace,
  };
}
