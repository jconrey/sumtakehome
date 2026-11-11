// The time card engine in JavaScript: hours worked from clock-in and clock-out times less unpaid breaks, for one or two
// workweeks, and their pay with federal overtime figured week by week (computeTimeCard). Mirror of
// src/Pay.Core/TimeCardCalculator.cs; both are checked against data/test-vectors/time-card.json. The rules (rounding
// increments, workweek days, meal-period minutes) and the overtime rule come from the year's tax data, inlined in the
// page by the server.
import { roundHalfUp } from './paycheck.js';

export const DAY_MINUTES = 24 * 60;

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** "HH:MM" (seconds ignored) as minutes after midnight, or null (mirror of TimeCardCalculator.ParseClock). */
export function parseClock(s) {
  const m = /^(\d{1,2}):(\d{2})(?::\d{2})?$/.exec(String(s ?? '').trim());
  if (!m) return null;
  const h = Number(m[1]);
  const min = Number(m[2]);
  return h <= 23 && min <= 59 ? h * 60 + min : null;
}

function day(d, increment, rules) {
  const timeIn = parseClock(d?.in);
  const timeOut = parseClock(d?.out);
  if (timeIn === null || timeOut === null) {
    return { worked: false, incomplete: (timeIn === null) !== (timeOut === null), overnight: false, inMinutes: null, outMinutes: null, minutes: 0, shortBreak: false };
  }
  const overnight = timeOut < timeIn;
  let inMinutes = timeIn;
  let outMinutes = overnight ? timeOut + DAY_MINUTES : timeOut;
  if (increment > 0) {
    inMinutes = roundHalfUp(inMinutes / increment, 0) * increment;
    outMinutes = roundHalfUp(outMinutes / increment, 0) * increment;
  }
  const breakMinutes = nonNegative(d.break);
  const minutes = Math.max(0, outMinutes - inMinutes - breakMinutes);
  return { worked: true, incomplete: false, overnight, inMinutes, outMinutes, minutes, shortBreak: breakMinutes > 0 && breakMinutes < rules.mealBreak.minutes };
}

/** input: { rate, round, weeks, days: [{ in, out, break }] } as typed. */
export function computeTimeCard(input, data) {
  const rules = data.timeCard;
  const rate = nonNegative(input.rate);
  const requested = /^\d+$/.test(String(input.round ?? '')) ? Number(input.round) : 0;
  const increment = rules.rounding.minutes.includes(requested) ? requested : 0;
  const weeks = String(input.weeks ?? '').trim() === '2' ? 2 : 1;
  const perWeek = rules.workweek.days;
  const typed = input.days ?? [];
  const days = Array.from({ length: weeks * perWeek }, (_, i) => day(typed[i], increment, rules));
  const weekMinutes = Array.from({ length: weeks }, (_, w) =>
    days.slice(w * perWeek, (w + 1) * perWeek).reduce((sum, d) => sum + d.minutes, 0));
  const total = weekMinutes.reduce((a, b) => a + b, 0);
  const limit = data.overtime.weeklyHoursThreshold * 60;
  const overtimeMinutes = weekMinutes.reduce((sum, m) => sum + Math.max(0, m - limit), 0);
  const hoursWorked = total / 60;
  const overtimeHours = overtimeMinutes / 60;
  const regularHours = (total - overtimeMinutes) / 60;
  const overtimeRate = rate * data.overtime.multiplier;
  const overtimeExact = overtimeRate * overtimeHours;
  const totalPay = round(rate * regularHours + overtimeExact);
  const overtimePay = round(overtimeExact);
  const regularPay = round(totalPay - overtimePay);

  return {
    weeks,
    roundMinutes: increment,
    days,
    weekMinutes,
    totalMinutes: total,
    hoursWorked,
    regularHours,
    overtimeHours,
    overtimeRate,
    regularPay,
    overtimePay,
    totalPay,
    trace: [
      { id: 'timecard.hoursWorked', amount: hoursWorked, source: null },
      { id: 'timecard.overtimeHours', amount: overtimeHours, source: 'dol-overtime' },
      { id: 'timecard.regularHours', amount: regularHours, source: null },
      { id: 'timecard.overtimeRate', amount: overtimeRate, source: 'dol-overtime' },
      { id: 'timecard.regularPay', amount: regularPay, source: null },
      { id: 'timecard.overtimePay', amount: overtimePay, source: 'dol-overtime' },
      { id: 'timecard.totalPay', amount: totalPay, source: null },
    ],
  };
}
