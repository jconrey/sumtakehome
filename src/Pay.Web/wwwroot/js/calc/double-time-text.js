// What the double time page says about a result. Mirror of src/Pay.Web/Site/DoubleTimeText.cs; both are checked
// against data/test-vectors/double-time-text.json. hourlyRate is the hourly rate as the engine read it.
import { formatNumber, money } from './paycheck-text.js';
import { hours, rate } from './overtime-text.js';

export function answerText(r, hourlyRate) {
  if (hourlyRate <= 0) return 'Enter your hourly rate to see your double time rate and pay.';
  const rates = `double time on ${rate(hourlyRate)} an hour is ${rate(r.doubleTimeRate)} an hour, and time and a half is ${rate(r.overtimeRate)}`;
  return r.hoursWorked > 0
    ? `${hours(r.hoursWorked)} pay ${money(r.totalPay)}: ${rates}.`
    : `${rates[0].toUpperCase()}${rates.slice(1)}.`;
}

export const lines = (r, hourlyRate) => [
  [`Regular pay (${hours(r.regularHours)} × ${rate(hourlyRate)})`, money(r.regularPay)],
  [`Time and a half (${hours(r.overtimeHours)} × ${rate(r.overtimeRate)})`, money(r.overtimePay)],
  [`Double time (${hours(r.doubleTimeHours)} × ${rate(r.doubleTimeRate)})`, money(r.doubleTimePay)],
  ['Total pay', money(r.totalPay)],
];

export function notes(r, data) {
  const out = [];
  if (r.averageHourly !== null && r.overtimeHours + r.doubleTimeHours > 0) {
    out.push(`That averages ${rate(r.averageHourly)} an hour across all ${hours(r.hoursWorked)}.`);
  }
  const weekly = data.overtime.weeklyHoursThreshold;
  if (r.regularHours > weekly) {
    out.push(`If these are one workweek's hours, federal law makes the ${hours(r.regularHours - weekly)} over ${formatNumber(weekly, 2)} overtime at time and a half, unless you're exempt.`);
  }
  return out;
}
