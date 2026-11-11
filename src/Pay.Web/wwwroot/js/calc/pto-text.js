// What the PTO page says about a result. Mirror of src/Pay.Web/Site/PtoText.cs; both are checked against
// data/test-vectors/pto-text.json. hourlyRate is the hourly rate as the engine read it.
import { formatNumber, money } from './paycheck-text.js';
import { hours, paycheckLabel, rate } from './overtime-text.js';

/** "15 days" or "1 day". */
export const days = (d) => `${formatNumber(d, 2)} ${d === 1 ? 'day' : 'days'}`;

/** "26 paychecks" or "1 paycheck". */
export const paychecks = (n) => `${formatNumber(n, 0)} ${n === 1 ? 'paycheck' : 'paychecks'}`;

/** Hours, with days in parentheses when the workday length is known: "120 hours (15 days)". */
export const hoursAndDays = (h, d) => (d === null ? hours(h) : `${hours(h)} (${days(d)})`);

export function answerText(r) {
  if (r.yearlyHours <= 0) {
    return 'Enter the paid time off you earn, as a yearly allowance or hours per hours worked, to see what each paycheck adds.';
  }
  let text = `You earn ${hours(r.perPaycheck)} of PTO each paycheck, ${hoursAndDays(r.yearlyHours, r.yearlyDays)} a year.`;
  if (r.paychecks > 0) {
    text += r.capped
      ? ` In ${paychecks(r.paychecks)} your balance would be ${hoursAndDays(r.balance, r.balanceDays)}, held there by the cap of ${hours(r.cap)}.`
      : ` In ${paychecks(r.paychecks)} your balance would be ${hoursAndDays(r.balance, r.balanceDays)}.`;
  }
  return text;
}

export function lines(r, hourlyRate, frequency) {
  const out = [
    ['PTO earned a year', hoursAndDays(r.yearlyHours, r.yearlyDays)],
    [paycheckLabel(frequency), hours(r.perPaycheck)],
    [r.paychecks > 0 ? `Balance after ${paychecks(r.paychecks)}` : 'Balance now', hoursAndDays(r.balance, r.balanceDays)],
  ];
  if (hourlyRate > 0) {
    out.push([`Balance at ${rate(hourlyRate)} an hour`, money(r.value)]);
    out.push([`A year's PTO at ${rate(hourlyRate)} an hour`, money(r.yearlyValue)]);
  }
  return out;
}

export function notes(r, data) {
  const out = [];
  if (r.hoursWorkedPerYear !== null && r.hoursWorkedPerYear > 0) {
    out.push(`Based on ${hours(r.hoursWorkedPerYear)} worked a year: your hours a week × ${formatNumber(data.payPeriods.weekly, 0)} weeks.`);
  }
  if (r.cap > 0) {
    if (r.startBalance >= r.cap) {
      out.push(`Your balance is already at or over the cap of ${hours(r.cap)}, so no more PTO is added until it drops below.`);
    } else if (r.paychecksToCap !== null) {
      out.push(r.capped
        ? `Your balance reaches the cap of ${hours(r.cap)} after ${paychecks(r.paychecksToCap)} and stops there.`
        : `At this rate your balance reaches the cap of ${hours(r.cap)} after ${paychecks(r.paychecksToCap)}.`);
    }
  }
  return out;
}
