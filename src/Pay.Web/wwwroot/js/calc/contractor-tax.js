// The 1099 tax calculator's engine in JavaScript (computeContractorTax): the year's federal tax on 1099 income.
// Mirror of src/Pay.Core/ContractorTax.cs (ContractorTaxCalculator); both are checked against
// data/test-vectors/contractor-tax.json. data is the year's merged tax data (TaxTables.ClientJson), inlined by the server:
// selfEmployment and socialSecurity (fica.json), incomeTaxRates and standardDeduction (income-tax.json), qbiDeduction,
// additionalMedicareTax and estimatedTaxPayments (self-employment.json), estimatedTax (federal.json).
import { roundHalfUp, selfEmploymentFigures } from './paycheck.js';
import { yearlyTax } from './overtime-deduction.js';

export const STATUSES = ['single', 'married', 'headOfHousehold', 'marriedSeparately'];

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

const round = (v) => roundHalfUp(v, 2);

/** The rate schedule row for the taxable income, [over, base, rate]: the last whose "over" it reaches. */
const rateRow = (data, status, taxable) => data.incomeTaxRates[status].filter((r) => taxable >= r[0]).at(-1);

/** input: { status, income, expenses } as typed. An unknown status counts as single. */
export function computeContractorTax(input, data) {
  const status = STATUSES.includes(input.status) ? input.status : 'single';
  const income = nonNegative(input.income);
  const expenses = nonNegative(input.expenses);
  const net = Math.max(0, income - expenses);
  const se = selfEmploymentFigures(net, data);
  const seTax = round(se.total);
  const seDeduction = round(seTax * data.selfEmployment.deductibleShare);
  const agi = net - seDeduction;
  const standard = data.standardDeduction[status];
  const before = Math.max(0, agi - standard);
  const q = data.qbiDeduction;
  const qbi = Math.max(0, net - seDeduction);
  const qbiEstimated = before <= q.threshold[status];
  const qbiDeduction = qbiEstimated
    ? round(Math.max(Math.min(qbi * q.rate, before * q.incomeLimitRate), qbi >= q.minimum.qualifiedIncome ? q.minimum.deduction : 0))
    : 0;
  const taxable = Math.max(0, before - qbiDeduction);
  const incomeTax = round(yearlyTax(data, status, taxable));
  const seIncome = se.owes ? se.netEarnings : 0;
  const additional = round(data.medicare.additionalRate * Math.max(0, seIncome - data.additionalMedicareTax.threshold[status]));
  const total = round(incomeTax + seTax + additional);
  const est = data.estimatedTaxPayments;
  const quarterly = round(total / est.installments);
  const step = (id, amount, source = null) => ({ id, amount, source });
  const trace = [
    step('c1099.income', income),
    step('c1099.expenses', expenses),
    step('c1099.netProfit', net),
    step('c1099.netEarnings', se.netEarnings, 'tc554'),
    step('c1099.seSocialSecurity', se.socialSecurity, 'tc554'),
    step('c1099.seMedicare', se.medicare, 'tc554'),
    step('c1099.seTax', seTax, 'sch-se-2026'),
    step('c1099.seDeduction', seDeduction, 'tc554'),
    step('c1099.agi', agi),
    step('c1099.standardDeduction', standard, data.standardDeduction.source),
    step('c1099.taxableBeforeQbi', before),
    step('c1099.qbi', qbi, 'i8995'),
    step('c1099.qbiDeduction', qbiDeduction, 'f8995'),
    step('c1099.taxableIncome', taxable),
    step('c1099.incomeTax', incomeTax, data.incomeTaxRates.source),
    step('c1099.additionalMedicare', additional, 'p505-2026'),
    step('c1099.totalTax', total),
    step('c1099.quarterly', quarterly, 'f1040es-2026'),
  ];
  return {
    status, income, expenses, netProfit: net, netEarnings: se.netEarnings, owesSelfEmploymentTax: se.owes,
    seSocialSecurity: se.socialSecurity, seMedicare: se.medicare, selfEmploymentTax: seTax, seDeduction, agi,
    standardDeduction: standard, taxableBeforeQbi: before, qbi, qbiEstimated, qbiDeduction, taxableIncome: taxable,
    incomeTax, marginalRate: rateRow(data, status, taxable)[2], additionalMedicareTax: additional, totalTax: total,
    quarterly, currentYearSafeHarbor: round(total * est.currentYearShare),
    estimatedPaymentsRequired: total >= data.estimatedTax.threshold,
    setAsidePercent: income > 0 ? total / income * 100 : null,
    leftAfterTax: net - total,
    trace,
  };
}
