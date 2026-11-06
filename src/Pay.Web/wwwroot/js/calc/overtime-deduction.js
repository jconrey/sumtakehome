// The no-tax-on-overtime engine in JavaScript (computeOvertimeDeduction).
// Mirror of src/Pay.Core/OvertimeDeduction.cs; both are checked against data/test-vectors/overtime-deduction.json.
// data: { years: { 2025: {incomeTaxRates, standardDeduction, overtimeDeduction}, 2026: {...} }, overtimeMultiplier },
// from data/tax/<year>/income-tax.json and the current year's federal overtime rule, inlined in the page by the server.
import { roundHalfUp } from './paycheck.js';

export const STATUSES = ['single', 'married', 'headOfHousehold', 'marriedSeparately'];

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** The rate table row for the taxable income, [over, base, rate]: the last whose "over" it reaches. */
const rateRow = (y, status, taxable) => y.incomeTaxRates[status].filter((r) => taxable >= r[0]).at(-1);

/** Tax on the taxable income from the year's rate table, not rounded. */
export function yearlyTax(y, status, taxable) {
  const [over, base, rate] = rateRow(y, status, taxable);
  return base + rate * (taxable - over);
}

/**
 * input: { year, status, known, rate, hours, weeks, magi } as typed. known (qualified overtime for the year) wins over
 * rate × hours × weeks when it's given (not null or undefined). An unknown year counts as the newest; an unknown status as single.
 */
export function computeOvertimeDeduction(input, data) {
  const years = Object.keys(data.years).map(Number);
  const year = years.includes(Number(input.year)) ? Number(input.year) : Math.max(...years);
  const y = data.years[year];
  const status = STATUSES.includes(input.status) ? input.status : 'single';
  const qualified = round(input.known != null
    ? nonNegative(input.known)
    : nonNegative(input.rate) * (data.overtimeMultiplier - 1) * nonNegative(input.hours) * nonNegative(input.weeks));
  const magi = nonNegative(input.magi);
  const ot = y.overtimeDeduction;
  const otSource = ot.source;
  const eligible = ot.cap[status] != null;
  const trace = [{ id: 'otd.qualified', amount: qualified, source: 'irc-225' }];
  let cap = 0;
  let limited = 0;
  let reduction = 0;
  let deduction = 0;
  if (eligible) {
    cap = ot.cap[status];
    limited = Math.min(qualified, cap);
    const start = ot.phaseOutStart[status];
    const steps = magi > start ? Math.floor((magi - start) / ot.phaseOutStep) : 0;
    reduction = steps * ot.phaseOutReduction;
    deduction = Math.max(0, limited - reduction);
    trace.push(
      { id: 'otd.cap', amount: cap, source: otSource },
      { id: 'otd.limited', amount: limited, source: otSource },
      { id: 'otd.magi', amount: magi, source: null },
      { id: 'otd.phaseOutStart', amount: start, source: otSource },
      { id: 'otd.reduction', amount: reduction, source: otSource },
      { id: 'otd.deduction', amount: deduction, source: otSource },
    );
  } else {
    trace.push({ id: 'otd.magi', amount: magi, source: null }, { id: 'otd.deduction', amount: 0, source: otSource });
  }

  const standard = y.standardDeduction[status];
  const taxableBefore = Math.max(0, magi - standard);
  const taxableAfter = Math.max(0, taxableBefore - deduction);
  const taxBefore = yearlyTax(y, status, taxableBefore);
  const taxAfter = yearlyTax(y, status, taxableAfter);
  const taxSaved = round(taxBefore - taxAfter);
  const ratesSource = y.incomeTaxRates.source;
  trace.push(
    { id: 'otd.standardDeduction', amount: standard, source: y.standardDeduction.source },
    { id: 'otd.taxableBefore', amount: taxableBefore, source: null },
    { id: 'otd.taxBefore', amount: taxBefore, source: ratesSource },
    { id: 'otd.taxableAfter', amount: taxableAfter, source: null },
    { id: 'otd.taxAfter', amount: taxAfter, source: ratesSource },
    { id: 'otd.taxSaved', amount: taxSaved, source: null },
  );
  return {
    year, status, eligible, qualified, cap, limited, reduction, deduction, standardDeduction: standard,
    taxableBefore, taxableAfter, taxBefore, taxAfter, taxSaved, marginalRate: rateRow(y, status, taxableBefore)[2], trace,
  };
}
