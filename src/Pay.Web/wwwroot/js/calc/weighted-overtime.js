// The weighted overtime engine in JavaScript: one workweek's pay at several rates, with overtime on the weighted
// average (computeWeightedOvertime). Mirror of src/Pay.Core/WeightedOvertimeCalculator.cs; both are checked against
// data/test-vectors/weighted-overtime.json. The federal overtime rule comes from the year's tax data, inlined in the
// page by the server.
import { roundHalfUp } from './paycheck.js';

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** input: { rows: [{ rate, hours }], otherPay } as typed. */
export function computeWeightedOvertime(input, data) {
  let ratePay = 0;
  let hours = 0;
  for (const row of input.rows ?? []) {
    const h = nonNegative(row.hours);
    ratePay += nonNegative(row.rate) * h;
    hours += h;
  }
  const other = nonNegative(input.otherPay);
  const straightExact = ratePay + other;
  const regularRate = hours > 0 ? straightExact / hours : null;
  const overtimeHours = Math.max(0, hours - data.overtime.weeklyHoursThreshold);
  const half = (regularRate ?? 0) * (data.overtime.multiplier - 1);
  const premiumExact = half * overtimeHours;
  const weeklyPay = round(straightExact + premiumExact);
  const overtimePremium = round(premiumExact);
  const straightPay = round(weeklyPay - overtimePremium);

  return {
    hoursWorked: hours,
    overtimeHours,
    regularRate,
    overtimeRate: regularRate === null ? null : regularRate * data.overtime.multiplier,
    straightPay,
    overtimePremium,
    weeklyPay,
    trace: [
      { id: 'weighted.ratePay', amount: ratePay, source: 'cfr-778-115' },
      { id: 'weighted.otherPay', amount: other, source: 'cfr-778-110' },
      { id: 'weighted.straightPay', amount: straightPay, source: null },
      { id: 'weighted.hoursWorked', amount: hours, source: null },
      { id: 'weighted.regularRate', amount: regularRate ?? 0, source: 'cfr-778-115' },
      { id: 'weighted.overtimeHours', amount: overtimeHours, source: 'dol-overtime' },
      { id: 'weighted.halfRate', amount: half, source: 'cfr-778-110' },
      { id: 'weighted.overtimePremium', amount: overtimePremium, source: 'cfr-778-110' },
      { id: 'weighted.weeklyPay', amount: weeklyPay, source: null },
    ],
  };
}
