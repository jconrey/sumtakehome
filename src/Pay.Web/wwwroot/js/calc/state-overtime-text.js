// What a state daily overtime page says about a result. Mirror of src/Pay.Web/Site/StateOvertimeText.cs; both are
// checked against data/test-vectors/california-overtime-text.json and state-overtime-text.json.
import { formatNumber, money } from './paycheck-text.js';
import { hours, rate } from './overtime-text.js';
import { hasDoubleTime } from './state-overtime.js';

export function answerText(r) {
  if (r.hoursWorked <= 0) return 'Enter the hours you worked each day to see your overtime.';
  if (r.overtimeHours <= 0 && r.doubleTimeHours <= 0) {
    if (r.dailyOvertimeApplies === false) return `${hours(r.hoursWorked)}, all at your regular rate: at your pay rate only the weekly limit counts, and the week didn't go over it.`;
    return `${hours(r.hoursWorked)}, all at your regular rate: no day went over the daily limit and the week didn't go over the weekly limit.`;
  }
  const overtime = `${hours(r.overtimeHours)} at time and a half (${rate(r.overtimeRate)} an hour)`;
  return r.doubleTimeHours > 0
    ? `${hours(r.hoursWorked)}: ${hours(r.regularHours)} regular, ${overtime} and ${hours(r.doubleTimeHours)} at double time (${rate(r.doubleTimeRate)} an hour).`
    : `${hours(r.hoursWorked)}: ${hours(r.regularHours)} regular and ${overtime}.`;
}

/** rule: data.stateOvertime[code]. */
export function lines(r, hourlyRate, rule) {
  const out = [
    [`Regular pay (${hours(r.regularHours)} × ${rate(hourlyRate)})`, money(r.regularPay)],
    [`Overtime pay (${hours(r.overtimeHours)} × ${rate(r.overtimeRate)})`, money(r.overtimePay)],
  ];
  if (hasDoubleTime(rule)) out.push([`Double time pay (${hours(r.doubleTimeHours)} × ${rate(r.doubleTimeRate)})`, money(r.doubleTimePay)]);
  out.push(['Pay for the week', money(r.weeklyPay)]);
  return out;
}

/** rule: data.stateOvertime[code]. */
export function notes(r, rule, data) {
  const out = [];
  const days = rule.workweek.days;
  if (r.seventhDay) {
    out.push(`You worked all ${days} days of the workweek, so day ${days} is your seventh consecutive day: its first ${hours(rule.seventhDayDoubleTimeAfter)} are time and a half and any more are double time.`);
  }
  const limit = rule.dailyRateLimit?.rate;
  if (limit !== undefined && r.hoursWorked > 0) {
    const weekly = formatNumber(rule.weekly.regularHours, 2);
    out.push(r.dailyOvertimeApplies
      ? `Daily overtime counts because you're paid less than ${money(limit)} an hour; at ${money(limit)} or more, ${rule.name} pays overtime only for hours over ${weekly} in the week.`
      : `At ${money(limit)} an hour or more, ${rule.name} pays overtime only for hours over ${weekly} in the week: daily overtime is for employees paid less than that.`);
  }
  if (r.weeklyOvertimeHours > 0) {
    out.push(`${hours(r.weeklyOvertimeHours)} of overtime come from going over ${formatNumber(rule.weekly.regularHours, 2)} regular hours in the week; hours already paid as daily overtime don't count toward the ${formatNumber(rule.weekly.regularHours, 2)}.`);
  }
  if (r.stateExtra > 0) {
    out.push(`Federal law alone, which counts only hours over ${formatNumber(data.overtime.weeklyHoursThreshold, 2)} in the week, would pay ${money(r.federalPay)}: ${rule.name}'s daily rules add ${money(r.stateExtra)}.`);
  }
  return out;
}
