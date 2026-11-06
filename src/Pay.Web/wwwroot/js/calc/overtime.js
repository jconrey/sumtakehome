// The overtime engine in JavaScript: one workweek's pay with overtime (computeOvertime).
// Mirror of src/Pay.Core/OvertimeCalculator.cs; both are checked against data/test-vectors/overtime.json.
// The federal overtime rule and the pay periods come from the year's tax data, inlined in the page by the server.
import { roundHalfUp } from './paycheck.js';

const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/**
 * input: { rate, hours, frequency, multiplier } as typed. A multiplier that's blank or below the federal multiple counts
 * as the federal multiple (the law's minimum); an unknown frequency counts as weekly.
 */
export function computeOvertime(input, data) {
  const rate = nonNegative(input.rate);
  const hours = nonNegative(input.hours);
  const multiple = Math.max(data.overtime.multiplier, nonNegative(input.multiplier));
  const weeks = data.payPeriods.weekly;
  const periods = data.payPeriods[FREQUENCIES.includes(input.frequency) ? input.frequency : 'weekly'];

  const regularHours = Math.min(hours, data.overtime.weeklyHoursThreshold);
  const overtimeHours = hours - regularHours;
  const overtimeRate = rate * multiple;
  const overtimeExact = overtimeRate * overtimeHours;
  const weeklyExact = rate * regularHours + overtimeExact;
  const weeklyPay = round(weeklyExact);
  const overtimePay = round(overtimeExact);
  const regularPay = round(weeklyPay - overtimePay);
  const perPaycheck = round(weeklyExact * weeks / periods);
  const yearlyPay = round(weeklyExact * weeks);

  return {
    regularHours,
    overtimeHours,
    multiplier: multiple,
    overtimeRate,
    regularPay,
    overtimePay,
    overtimePremium: round(rate * (multiple - 1) * overtimeHours),
    weeklyPay,
    perPaycheck,
    yearlyPay,
    averageHourly: hours > 0 ? weeklyExact / hours : null,
    trace: [
      { id: 'overtime.hoursWorked', amount: hours, source: null },
      { id: 'overtime.regularHours', amount: regularHours, source: 'dol-overtime' },
      { id: 'overtime.overtimeHours', amount: overtimeHours, source: 'dol-overtime' },
      { id: 'overtime.overtimeRate', amount: overtimeRate, source: 'dol-overtime' },
      { id: 'overtime.regularPay', amount: regularPay, source: null },
      { id: 'overtime.overtimePay', amount: overtimePay, source: 'dol-overtime' },
      { id: 'overtime.weeklyPay', amount: weeklyPay, source: null },
      { id: 'overtime.perPaycheck', amount: perPaycheck, source: 'p15t' },
      { id: 'overtime.yearlyPay', amount: yearlyPay, source: null },
    ],
  };
}
