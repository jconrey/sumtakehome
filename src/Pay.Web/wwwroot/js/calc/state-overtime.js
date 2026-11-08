// The state daily overtime engine in JavaScript: one workweek under a state's daily overtime rule
// (computeStateOvertime). Mirror of src/Pay.Core/StateOvertimeCalculator.cs; both are checked against
// data/test-vectors/california-overtime.json. The rule (data.stateOvertime[code]) and the federal rule come from the
// year's tax data, inlined in the page by the server.
import { roundHalfUp } from './paycheck.js';

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** input: { rate, days: [hours, ...] } as typed, days in workweek order. rule: data.stateOvertime[code]. */
export function computeStateOvertime(input, rule, data) {
  const rate = nonNegative(input.rate);
  const typed = input.days ?? [];
  const days = Array.from({ length: rule.workweek.days }, (_, i) => Math.min(nonNegative(typed[i]), rule.workday.hours));
  const seventhDay = days.every((h) => h > 0);

  const perDay = [];
  let dailyOt = 0;
  let dailyDt = 0;
  let seventhOt = 0;
  let seventhDt = 0;
  days.forEach((h, i) => {
    if (seventhDay && i === days.length - 1) {
      seventhOt = Math.min(h, rule.seventhDayDoubleTimeAfter);
      seventhDt = Math.max(0, h - rule.seventhDayDoubleTimeAfter);
      perDay.push({ regular: 0, overtime: seventhOt, doubleTime: seventhDt });
      return;
    }
    const ot = Math.min(Math.max(0, h - rule.dailyOvertimeAfter), rule.dailyDoubleTimeAfter - rule.dailyOvertimeAfter);
    const dt = Math.max(0, h - rule.dailyDoubleTimeAfter);
    dailyOt += ot;
    dailyDt += dt;
    perDay.push({ regular: Math.min(h, rule.dailyOvertimeAfter), overtime: ot, doubleTime: dt });
  });

  const hours = days.reduce((a, b) => a + b, 0);
  const dailyRegular = perDay.reduce((a, d) => a + d.regular, 0);
  const weeklyOt = Math.max(0, dailyRegular - rule.weekly.regularHours);
  const regularHours = dailyRegular - weeklyOt;
  const overtimeHours = dailyOt + seventhOt + weeklyOt;
  const doubleTimeHours = dailyDt + seventhDt;
  const overtimeRate = rate * rule.overtimeMultiplier;
  const doubleTimeRate = rate * rule.doubleTimeMultiplier;
  const otExact = overtimeRate * overtimeHours;
  const dtExact = doubleTimeRate * doubleTimeHours;
  const weeklyPay = round(rate * regularHours + otExact + dtExact);
  const overtimePay = round(otExact);
  const doubleTimePay = round(dtExact);
  const regularPay = round(weeklyPay - overtimePay - doubleTimePay);
  const { weeklyHoursThreshold: fedAfter, multiplier: fedMultiple } = data.overtime;
  const federalPay = round(rate * Math.min(hours, fedAfter) + rate * fedMultiple * Math.max(0, hours - fedAfter));

  return {
    hoursWorked: hours,
    seventhDay,
    days: perDay,
    regularHours,
    overtimeHours,
    doubleTimeHours,
    weeklyOvertimeHours: weeklyOt,
    overtimeRate,
    doubleTimeRate,
    regularPay,
    overtimePay,
    doubleTimePay,
    weeklyPay,
    federalPay,
    stateExtra: round(weeklyPay - federalPay),
    trace: [
      { id: 'dailyot.hoursWorked', amount: hours, source: null },
      { id: 'dailyot.dailyOvertime', amount: dailyOt, source: rule.source },
      { id: 'dailyot.dailyDoubleTime', amount: dailyDt, source: rule.source },
      { id: 'dailyot.seventhDayOvertime', amount: seventhOt, source: rule.source },
      { id: 'dailyot.seventhDayDoubleTime', amount: seventhDt, source: rule.source },
      { id: 'dailyot.weeklyOvertime', amount: weeklyOt, source: rule.weekly.source },
      { id: 'dailyot.regularHours', amount: regularHours, source: null },
      { id: 'dailyot.overtimeHours', amount: overtimeHours, source: null },
      { id: 'dailyot.doubleTimeHours', amount: doubleTimeHours, source: null },
      { id: 'dailyot.overtimeRate', amount: overtimeRate, source: rule.source },
      { id: 'dailyot.doubleTimeRate', amount: doubleTimeRate, source: rule.source },
      { id: 'dailyot.regularPay', amount: regularPay, source: null },
      { id: 'dailyot.overtimePay', amount: overtimePay, source: null },
      { id: 'dailyot.doubleTimePay', amount: doubleTimePay, source: null },
      { id: 'dailyot.weeklyPay', amount: weeklyPay, source: null },
      { id: 'dailyot.federalPay', amount: federalPay, source: 'dol-overtime' },
    ],
  };
}
