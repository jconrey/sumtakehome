// What the overtime page says about a result. Mirror of src/Pay.Web/Site/OvertimeText.cs; both are checked against
// data/test-vectors/overtime-text.json.
import { formatNumber, money } from './paycheck-text.js';

/** "40 hours" or "1 hour". */
export const hours = (h) => `${formatNumber(h, 2)} ${h === 1 ? 'hour' : 'hours'}`;

/** An hourly rate: dollars and cents, or to a tenth of a cent when the overtime rate has one ($33.555). */
export const rate = (v) => (Math.abs(v * 100 - Math.round(v * 100)) < 1e-6 ? money(v) : `$${formatNumber(v, 3)}`);

/** "time and a half", "double time" or "1.75×". */
export function multipleText(m) {
  if (m === 1.5) return 'time and a half';
  if (m === 2) return 'double time';
  return `${formatNumber(m, 2)}×`;
}

const PAYCHECK_LABEL = {
  weekly: 'Per paycheck (weekly)',
  biweekly: 'Per paycheck (every two weeks)',
  semimonthly: 'Per paycheck (twice a month)',
  monthly: 'Per paycheck (monthly)',
};
export const paycheckLabel = (frequency) => PAYCHECK_LABEL[frequency] ?? PAYCHECK_LABEL.weekly;

export function answerText(r, hourlyRate, data) {
  const worked = hours(r.regularHours + r.overtimeHours);
  return r.overtimeHours > 0
    ? `${worked} at ${rate(hourlyRate)} an hour: ${hours(r.regularHours)} regular and ${hours(r.overtimeHours)} of overtime at ${rate(r.overtimeRate)} an hour (${multipleText(r.multiplier)}).`
    : `${worked} at ${rate(hourlyRate)} an hour, with no overtime: it starts after ${hours(data.overtime.weeklyHoursThreshold)} in a workweek.`;
}

export function lines(r, hourlyRate, frequency, data) {
  return [
    [`Regular pay (${hours(r.regularHours)} × ${rate(hourlyRate)})`, money(r.regularPay)],
    [`Overtime pay (${hours(r.overtimeHours)} × ${rate(r.overtimeRate)})`, money(r.overtimePay)],
    ['Pay for the week', money(r.weeklyPay)],
    [paycheckLabel(frequency), money(r.perPaycheck)],
    [`Per year (${formatNumber(data.payPeriods.weekly, 0)} weeks)`, money(r.yearlyPay)],
  ];
}

export function notes(r, data) {
  const out = [];
  if (r.overtimeHours > 0) {
    out.push(`${money(r.overtimePremium)} of the overtime pay is the extra over your regular rate${r.multiplier === 1.5 ? ', the “half” in time and a half.' : '.'}`);
  }
  if (r.multiplier > data.overtime.multiplier) {
    out.push(`Federal law requires at least ${multipleText(data.overtime.multiplier)}; more, such as double time, comes from your employer, a union contract or state law.`);
  }
  if (r.averageHourly !== null) out.push(`That averages ${money(r.averageHourly)} for every hour worked.`);
  return out;
}
