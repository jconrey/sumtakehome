// What the salary to hourly page says about a result. Mirror of src/Pay.Web/Site/SalaryToHourlyText.cs; both are
// checked against data/test-vectors/salary-to-hourly-text.json.
import { formatNumber, money } from './paycheck-text.js';
import { hours } from './overtime-text.js';

const PER_TEXT = {
  hour: 'an hour',
  week: 'a week',
  biweekly: 'every two weeks',
  semimonthly: 'twice a month',
  month: 'a month',
  year: 'a year',
};

/** "a year", "an hour", "every two weeks". */
export const perText = (per) => PER_TEXT[per] ?? PER_TEXT.year;

/** "50 weeks" or "1 week". */
export const weeks = (w) => `${formatNumber(w, 2)} ${w === 1 ? 'week' : 'weeks'}`;

/** The big number: yearly pay for an hourly rate, the hourly rate for any other pay. */
export const primary = (r) => (r.per === 'hour'
  ? ['Yearly salary, before taxes', money(r.yearlyPay)]
  : ['Hourly rate, before taxes', r.hourlyRate === null ? '—' : money(r.hourlyRate)]);

export function answerText(r) {
  if (r.amount <= 0) return 'Enter your pay to see it as an hourly rate, a yearly salary and every paycheck.';
  if (r.weeksWorked <= 0) return "With every week of the year unpaid, there's no yearly pay to convert.";
  if (r.hoursPerYear <= 0) {
    return r.per === 'hour'
      ? 'Enter your hours per week to see your yearly pay.'
      : 'Enter your hours per week to see your hourly rate.';
  }
  const schedule = `${hours(r.hoursPerWeek)} a week${r.unpaidWeeks > 0 ? ` for ${weeks(r.weeksWorked)}` : ''}`;
  return r.per === 'hour'
    ? `${money(r.amount)} an hour for ${schedule} is ${money(r.yearlyPay)} a year (${hours(r.hoursPerYear)}).`
    : `${money(r.amount)} ${perText(r.per)} for ${schedule} is ${money(r.hourlyRate)} an hour (${hours(r.hoursPerYear)} a year).`;
}

export const lines = (r) => [
  ['Hourly', r.hourlyRate === null ? '—' : money(r.hourlyRate)],
  ['Weekly', money(r.weeklyPay)],
  ['Every two weeks', money(r.biweeklyPay)],
  ['Twice a month', money(r.semimonthlyPay)],
  ['Monthly', money(r.monthlyPay)],
  ['Yearly', money(r.yearlyPay)],
];

export function notes(r, data) {
  const out = [];
  if (r.unpaidWeeks > 0 && r.weeksWorked > 0 && r.yearlyPay > 0) {
    out.push(`With ${weeks(r.unpaidWeeks)} unpaid, the weekly to monthly figures spread the year's pay evenly; a week you work pays ${money(r.workedWeekPay)}.`);
  }
  const threshold = data.overtime.weeklyHoursThreshold;
  if (r.amount > 0 && r.hoursPerWeek > threshold) {
    out.push(`These figures pay every hour at the same rate. Unless you're exempt, federal law pays the ${hours(r.hoursPerWeek - threshold)} over ${formatNumber(threshold, 2)} each week at time and a half.`);
  }
  return out;
}
