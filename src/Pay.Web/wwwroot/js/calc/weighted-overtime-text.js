// What the weighted overtime page says about a result. Mirror of src/Pay.Web/Site/WeightedOvertimeText.cs; both are
// checked against data/test-vectors/weighted-overtime-text.json.
import { money } from './paycheck-text.js';
import { hours, multipleText, rate } from './overtime-text.js';

/** The overtime premium per hour: the regular rate × (the multiple − 1). */
export const halfRate = (r, data) => (r.regularRate ?? 0) * (data.overtime.multiplier - 1);

export function answerText(r, data) {
  if (r.regularRate === null) return 'Enter the hours you worked at each rate to see your regular rate and overtime.';
  return r.overtimeHours > 0
    ? `${hours(r.hoursWorked)} at a weighted average of ${rate(r.regularRate)} an hour: ${hours(r.overtimeHours)} of overtime add ${money(r.overtimePremium)} on top of straight-time pay.`
    : `${hours(r.hoursWorked)} at a weighted average of ${rate(r.regularRate)} an hour, with no overtime: it starts after ${hours(data.overtime.weeklyHoursThreshold)} in a workweek.`;
}

export function lines(r, data) {
  const out = [[`Straight-time pay (${hours(r.hoursWorked)})`, money(r.straightPay)]];
  if (r.regularRate !== null) {
    out.push(['Regular rate (weighted average)', rate(r.regularRate)]);
    out.push([`Overtime premium (${hours(r.overtimeHours)} × ${rate(halfRate(r, data))})`, money(r.overtimePremium)]);
  }
  out.push(['Pay for the week', money(r.weeklyPay)]);
  return out;
}

export function notes(r, data) {
  if (r.overtimeHours <= 0 || r.overtimeRate === null) return [];
  return [
    `That's ${rate(r.overtimeRate)} for each overtime hour (${multipleText(data.overtime.multiplier)} of the regular rate): straight time, already in your pay, plus a ${rate(halfRate(r, data))} premium.`,
  ];
}
