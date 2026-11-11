// What the time card page says about a result. Mirror of src/Pay.Web/Site/TimeCardText.cs; both are checked against
// data/test-vectors/time-card-text.json. hourlyRate is the hourly rate as the engine read it.
import { roundHalfUp } from './paycheck.js';
import { formatNumber, money } from './paycheck-text.js';
import { hours, rate } from './overtime-text.js';
import { DAY_MINUTES } from './time-card.js';

/** The days of a workweek as the form labels them, from its first day. */
export const DAY_NAMES = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

/** Minutes as hours:minutes, to the nearest minute: 38:30, 0:45, 1,000:00. */
export function clock(minutes) {
  const whole = roundHalfUp(minutes, 0);
  return `${formatNumber(Math.floor(whole / 60), 0)}:${String(whole % 60).padStart(2, '0')}`;
}

/** "38:30 (38.5 hours)". */
export const both = (minutes) => `${clock(minutes)} (${hours(minutes / 60)})`;

/** Minutes from the day's midnight as a 12-hour time, "(next day)" from 24 hours on: 9:00 AM, 6:30 AM (next day). */
export function timeOfDay(minutes) {
  const whole = Math.trunc(minutes);
  const m = whole % DAY_MINUTES;
  const h = Math.floor(m / 60);
  const text = `${h % 12 === 0 ? 12 : h % 12}:${String(m % 60).padStart(2, '0')} ${h < 12 ? 'AM' : 'PM'}`;
  return whole >= DAY_MINUTES ? `${text} (next day)` : text;
}

/** A day's label: "Mon", or "Mon (week 2)" on a two-week card. */
export const dayLabel = (index, weeks) =>
  (weeks === 2 ? `${DAY_NAMES[index % 7]} (week ${Math.floor(index / 7) + 1})` : DAY_NAMES[index % 7]);

/** The total beside a day's inputs: "8:00 (8 hours)", a prompt when only one time is in, or nothing. */
export const dayTotal = (d) => (d.worked ? both(d.minutes) : d.incomplete ? 'Enter both times to count this day.' : '');

export function answerText(r, hourlyRate) {
  if (!r.days.some((d) => d.worked)) return 'Enter a clock-in and clock-out time for each day you worked to add up your hours.';
  let text = `${clock(r.totalMinutes)} worked, or ${hours(r.hoursWorked)}`;
  if (r.overtimeHours > 0) text += `, including ${hours(r.overtimeHours)} of overtime`;
  return text + (hourlyRate > 0
    ? `: ${money(r.totalPay)} before taxes at ${rate(hourlyRate)} an hour.`
    : '. Add your hourly rate to see your pay.');
}

export function lines(r, hourlyRate, data) {
  const out = [];
  if (r.weeks === 2) r.weekMinutes.forEach((m, w) => out.push([`Week ${w + 1}`, both(m)]));
  out.push(['Total hours', both(r.totalMinutes)]);
  out.push(['Regular hours', hours(r.regularHours)]);
  out.push([`Overtime hours (over ${formatNumber(data.overtime.weeklyHoursThreshold, 2)} in a workweek)`, hours(r.overtimeHours)]);
  if (hourlyRate > 0) {
    out.push([`Regular pay (${hours(r.regularHours)} × ${rate(hourlyRate)})`, money(r.regularPay)]);
    out.push([`Overtime pay (${hours(r.overtimeHours)} × ${rate(r.overtimeRate)})`, money(r.overtimePay)]);
    out.push(['Total pay', money(r.totalPay)]);
  }
  return out;
}

/** Each day worked: [label, the times used, hours as h:mm, hours as a decimal]. */
export const dayRows = (r) => r.days.flatMap((d, i) => (d.worked
  ? [[dayLabel(i, r.weeks), `${timeOfDay(d.inMinutes)} – ${timeOfDay(d.outMinutes)}`, clock(d.minutes), formatNumber(d.minutes / 60, 2)]]
  : []));

export function notes(r, data) {
  const out = [];
  if (r.roundMinutes > 0) {
    out.push(`Clock times rounded to the nearest ${formatNumber(r.roundMinutes, 0)} minutes. Federal rules accept rounding only if, over time, it doesn't shortchange you for time you actually worked.`);
  }
  const incomplete = r.days.filter((d) => d.incomplete).length;
  if (incomplete > 0) {
    out.push(incomplete === 1
      ? 'A day with only one of its times entered isn\'t counted.'
      : `${incomplete} days with only one of their times entered aren't counted.`);
  }
  if (r.days.some((d) => d.overnight)) {
    out.push('A clock-out earlier than the clock-in counts as the next day, for a shift past midnight.');
  }
  const shortBreaks = r.days.filter((d) => d.shortBreak).length;
  if (shortBreaks > 0) {
    const meal = formatNumber(data.timeCard.mealBreak.minutes, 0);
    out.push((shortBreaks === 1 ? `One day has an unpaid break under ${meal} minutes.` : `${shortBreaks} days have unpaid breaks under ${meal} minutes.`)
      + ` Federal rules count short rest breaks as hours worked; a meal break is ordinarily ${meal} minutes or more, so check that it's really unpaid.`);
  }
  if (r.weeks === 2) {
    out.push('Overtime is figured for each workweek on its own: federal law doesn\'t average hours over two weeks.');
  }
  return out;
}
