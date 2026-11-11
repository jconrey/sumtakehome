// The salary to hourly engine in JavaScript: one amount of pay as an hourly rate and per week, paycheck and year
// (computeSalaryToHourly). Mirror of src/Pay.Core/SalaryToHourlyCalculator.cs; both are checked against
// data/test-vectors/salary-to-hourly.json. A salary is reduced to its weekly equivalent and divided by the hours it pays
// for (29 CFR 778.113); weeks and paychecks in a year come from the year's tax data (payPeriods, IRS Publication 15-T),
// inlined in the page by the server.
import { roundHalfUp } from './paycheck.js';

/** What an amount can cover, as the query string names it (mirror of SalaryToHourlyCalculator.Key). */
export const PERS = ['hour', 'week', 'biweekly', 'semimonthly', 'month', 'year'];

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** Anything but a known period is a year (mirror of SalaryToHourlyCalculator.Parse). */
export const parsePer = (per) => (PERS.includes(per) ? per : 'year');

/** How many times a year the amount is paid (mirror of SalaryToHourlyCalculator.PeriodsPerYear). */
export function periodsPerYear(per, data) {
  const p = data.payPeriods;
  return { week: p.weekly, biweekly: p.biweekly, semimonthly: p.semimonthly, month: p.monthly, year: 1 }[per];
}

/** input: { amount, per, hoursPerWeek, unpaidWeeks } as typed. */
export function computeSalaryToHourly(input, data) {
  const weeks = data.payPeriods.weekly;
  const per = parsePer(input.per);
  const amount = nonNegative(input.amount);
  const hours = nonNegative(input.hoursPerWeek);
  const unpaid = Math.min(nonNegative(input.unpaidWeeks), weeks);
  const weeksWorked = weeks - unpaid;
  const hoursPerYear = hours * weeksWorked;

  let yearlyExact;
  let hourlyExact;
  if (per === 'hour') {
    yearlyExact = amount * hoursPerYear;
    hourlyExact = amount;
  } else {
    yearlyExact = amount * periodsPerYear(per, data);
    hourlyExact = hoursPerYear > 0 ? yearlyExact / hoursPerYear : null;
  }

  const hourlyRate = hourlyExact === null ? null : round(hourlyExact);
  const weeklyPay = round(yearlyExact / weeks);
  const biweeklyPay = round(yearlyExact / data.payPeriods.biweekly);
  const semimonthlyPay = round(yearlyExact / data.payPeriods.semimonthly);
  const monthlyPay = round(yearlyExact / data.payPeriods.monthly);
  const yearlyPay = round(yearlyExact);
  const workedWeekPay = weeksWorked > 0 ? round(yearlyExact / weeksWorked) : 0;

  const trace = [
    { id: 'salaryhourly.hoursPerYear', amount: hoursPerYear, source: 'p15t' },
    { id: 'salaryhourly.yearlyPay', amount: yearlyPay, source: null },
    { id: 'salaryhourly.hourlyRate', amount: hourlyRate ?? 0, source: 'cfr-778-113' },
    { id: 'salaryhourly.weeklyPay', amount: weeklyPay, source: 'p15t' },
    { id: 'salaryhourly.biweeklyPay', amount: biweeklyPay, source: 'p15t' },
    { id: 'salaryhourly.semimonthlyPay', amount: semimonthlyPay, source: 'p15t' },
    { id: 'salaryhourly.monthlyPay', amount: monthlyPay, source: 'p15t' },
  ];
  if (unpaid > 0) trace.push({ id: 'salaryhourly.workedWeekPay', amount: workedWeekPay, source: null });

  return {
    amount,
    per,
    hoursPerWeek: hours,
    unpaidWeeks: unpaid,
    weeksWorked,
    hoursPerYear,
    hourlyRate,
    weeklyPay,
    biweeklyPay,
    semimonthlyPay,
    monthlyPay,
    yearlyPay,
    workedWeekPay,
    trace,
  };
}
