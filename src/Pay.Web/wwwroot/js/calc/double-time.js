// The double time engine in JavaScript: pay for hours already sorted into regular, time and a half and double time
// (computeDoubleTime). Mirror of src/Pay.Core/DoubleTimeCalculator.cs; both are checked against
// data/test-vectors/double-time.json. Time and a half is the federal multiple; federal law sets no double time, so its
// multiple is California's (stateOvertime.CA.doubleTimeMultiplier). Both come from the year's tax data, inlined in
// the page by the server.
import { roundHalfUp } from './paycheck.js';

/** The state whose rule gives the double-time multiple (mirror of DoubleTimeCalculator.DoubleTimeState). */
export const DOUBLE_TIME_STATE = 'CA';

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** input: { rate, regularHours, overtimeHours, doubleTimeHours } as typed. */
export function computeDoubleTime(input, data) {
  const rate = nonNegative(input.rate);
  const regularHours = nonNegative(input.regularHours);
  const overtimeHours = nonNegative(input.overtimeHours);
  const doubleTimeHours = nonNegative(input.doubleTimeHours);
  const hours = regularHours + overtimeHours + doubleTimeHours;
  const overtimeRate = rate * data.overtime.multiplier;
  const doubleTimeRate = rate * data.stateOvertime[DOUBLE_TIME_STATE].doubleTimeMultiplier;
  const overtimeExact = overtimeRate * overtimeHours;
  const doubleExact = doubleTimeRate * doubleTimeHours;
  const totalExact = rate * regularHours + overtimeExact + doubleExact;
  const totalPay = round(totalExact);
  const overtimePay = round(overtimeExact);
  const doubleTimePay = round(doubleExact);
  const regularPay = round(totalPay - overtimePay - doubleTimePay);

  return {
    hoursWorked: hours,
    regularHours,
    overtimeHours,
    doubleTimeHours,
    overtimeRate,
    doubleTimeRate,
    regularPay,
    overtimePay,
    doubleTimePay,
    totalPay,
    averageHourly: hours > 0 ? totalExact / hours : null,
    trace: [
      { id: 'doubletime.hoursWorked', amount: hours, source: null },
      { id: 'doubletime.overtimeRate', amount: overtimeRate, source: 'dol-overtime' },
      { id: 'doubletime.doubleTimeRate', amount: doubleTimeRate, source: 'dir-overtime' },
      { id: 'doubletime.regularPay', amount: regularPay, source: null },
      { id: 'doubletime.overtimePay', amount: overtimePay, source: 'dol-overtime' },
      { id: 'doubletime.doubleTimePay', amount: doubleTimePay, source: 'dir-overtime' },
      { id: 'doubletime.totalPay', amount: totalPay, source: null },
    ],
  };
}
