// What the PTO page's time-off planner says about a plan. Mirror of src/Pay.Web/Site/PlannerText.cs; both are checked
// against data/test-vectors/pto-planner-text.json. hoursPerDay is the workday as the engine read it.
import { hours } from './overtime-text.js';
import { paychecks } from './pto-text.js';

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const WEEKDAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

const split = (s) => {
  const [y, m, d] = s.split('-').map(Number);
  return { y, m, d, wd: new Date(Date.UTC(y, m - 1, d)).getUTCDay() };
};

/** "Sat, Nov 21" from "2026-11-21". */
export function shortDate(s) {
  const { m, d, wd } = split(s);
  return `${WEEKDAYS[wd]}, ${MONTHS[m - 1].slice(0, 3)} ${d}`;
}

/** "November 11, 2027". */
export function longDate(s) {
  const { y, m, d } = split(s);
  return `${MONTHS[m - 1]} ${d}, ${y}`;
}

/** "Sat, Nov 21 – Sun, Nov 29, 2026", with the year on both ends when they differ. */
export function range(start, end) {
  const a = split(start).y, b = split(end).y;
  if (start === end) return `${shortDate(start)}, ${a}`;
  return a === b ? `${shortDate(start)} – ${shortDate(end)}, ${b}` : `${shortDate(start)}, ${a} – ${shortDate(end)}, ${b}`;
}

export const monthTitle = (year, month) => `${MONTHS[month - 1]} ${year}`;
/** A calendar day's classes: "cal-pto", "cal-holiday cal-payday". */
export const cellClass = (kind, payday) => `cal-${kind}${payday ? ' cal-payday' : ''}`;

/** What a screen reader hears after the day's number: " PTO day", " holiday, payday". */
export function cellLabel(kind, payday) {
  const label = kind === 'pto' ? ' PTO day' : kind === 'holiday' ? ' holiday' : '';
  return payday ? (label === '' ? ' payday' : `${label}, payday`) : label;
}

export const ptoDays =(n) => (n === 1 ? '1 PTO day' : `${n} PTO days`);
export const daysOff = (n) => (n === 1 ? '1 day off' : `${n} days off`);
export const breaks = (n) => (n === 1 ? '1 break' : `${n} breaks`);

export function answer(r, hoursPerDay) {
  if (hoursPerDay <= 0) return 'Enter the hours in your workday above to plan days off around your holidays.';
  if (r.holidays.length === 0) return 'Pick your holidays to see the best days to take off.';
  if (r.breaks.length === 0) {
    return "Your PTO doesn't cover a day off next to a holiday in the next 12 months. Check your balance, PTO per paycheck and reserve.";
  }
  return `Use ${ptoDays(r.ptoDays)} (${hours(r.ptoHours)}) for ${daysOff(r.daysOff)} in ${breaks(r.breaks.length)} by ${longDate(r.end)}.`;
}

/** The dates planned and what the plan assumes. */
export const asOf = (r) =>
  `Planned from ${longDate(r.start)} to ${longDate(r.end)}. An estimate, not a promise: your employer approves time off and may add, round or limit PTO differently. Mondays to Fridays count as workdays.`;

export const breakRows =(r) => r.breaks.map((b) =>
  [range(b.start, b.end), daysOff(b.days), `${ptoDays(b.ptoDays)} (${hours(b.ptoHours)})`, b.holidays.join(', '), hours(b.balanceAfter ?? 0)]);

export const ideaRows = (r) => r.ideas.map((b) =>
  [range(b.start, b.end), daysOff(b.days), `${ptoDays(b.ptoDays)} (${hours(b.ptoHours)})`, b.holidays.join(', ')]);

export const holidayRows = (r) => r.holidays.map((h) => [`${shortDate(h.date)}, ${split(h.date).y}`, h.name]);

export function notes(r, hoursPerDay) {
  const out = [];
  if (hoursPerDay <= 0) return out;
  if (r.breaks.length > 0) out.push(`Days off include the weekends and holidays inside each break; each PTO day uses ${hours(hoursPerDay)}.`);
  out.push(`Balance on ${longDate(r.end)}: ${hours(r.endBalance)}, after ${hours(r.accrued)} added over ${paychecks(r.paydays)}.`);
  if (r.lostToCap > 1e-9) out.push(`The cap keeps ${hours(r.lostToCap)} of PTO from being added, even with these breaks.`);
  if (r.forfeited > 1e-9) {
    out.push(`${hours(r.forfeited)} would be lost at the end of December under your carryover limit. Take more time off before then to use it.`);
  }
  return out;
}
