// What the 1099 tax calculator says about a result. Mirror of src/Pay.Web/Site/ContractorTaxText.cs; both are checked
// against data/test-vectors/contractor-tax-text.json. data is the year's merged tax data, as computeContractorTax gets it.
import { dollars, formatNumber, money } from './paycheck-text.js';

/** "2027-01-15" → "January 15, 2027". */
export function dateText(iso) {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric', timeZone: 'UTC' });
}

export function answerText(r, year) {
  if (r.income === 0) return 'Enter your 1099 income to see the tax to set aside.';
  if (r.netProfit === 0) return `Your expenses are at least your 1099 income, so there's no profit to tax for ${year}.`;
  if (r.totalTax === 0) {
    return `There's no federal tax on ${money(r.netProfit)} of profit for ${year}: it's too little for self-employment tax, and under the standard deduction.`;
  }
  const parts = r.additionalMedicareTax > 0
    ? `${money(r.selfEmploymentTax)} self-employment tax, ${money(r.incomeTax)} income tax and ${money(r.additionalMedicareTax)} Additional Medicare Tax`
    : `${money(r.selfEmploymentTax)} self-employment tax and ${money(r.incomeTax)} income tax`;
  return `Expect about ${money(r.totalTax)} in federal tax for ${year} (${parts}). Set aside ${formatNumber(r.setAsidePercent, 1)}% of each 1099 payment.`;
}

export function lines(r) {
  const out = [['1099 income', money(r.income)]];
  if (r.expenses > 0) out.push(['Business expenses', `−${money(r.expenses)}`]);
  out.push(['Net profit', money(r.netProfit)], ['Self-employment tax', money(r.selfEmploymentTax)], ['Federal income tax', money(r.incomeTax)]);
  if (r.additionalMedicareTax > 0) out.push(['Additional Medicare Tax', money(r.additionalMedicareTax)]);
  out.push(['Total federal tax', money(r.totalTax)], ['Each quarterly payment', money(r.quarterly)], ['Left after federal tax', money(r.leftAfterTax)]);
  return out;
}

/** The estimated tax payments as [due date, amount]; none when they aren't required. */
export function schedule(r, data) {
  return r.estimatedPaymentsRequired ? data.estimatedTaxPayments.dueDates.map((d) => [dateText(d), money(r.quarterly)]) : [];
}

/** What the estimate assumes and leaves out, for this result. */
export function notes(r, data) {
  const est = data.estimatedTaxPayments;
  const pct = (share) => formatNumber(share * 100, 0);
  const out = ["Federal tax on this income only: no W-2 wages or other income, the standard deduction and no credits. State and local income taxes aren't included."];
  if (r.estimatedPaymentsRequired) {
    out.push(`To avoid an underpayment penalty, pay at least the smaller of ${money(r.currentYearSafeHarbor)} (${pct(est.currentYearShare)}% of this year's tax) or ${pct(est.priorYearShare)}% of last year's tax (${pct(est.higherIncomePriorYearShare)}% if last year's AGI was over ${dollars(est.higherIncomeAgi[r.status])}).`);
  } else if (r.totalTax > 0) {
    out.push(`With less than ${dollars(data.estimatedTax.threshold)} of tax for the year, you generally don't have to make estimated payments; you can pay it with your return.`);
  }
  if (!r.qbiEstimated) {
    out.push(`Above ${dollars(data.qbiDeduction.threshold[r.status])} of taxable income, the qualified business income deduction depends on your type of business, wages you pay and property (Form 8995-A), so it isn't included. Your tax may be lower.`);
  } else if (r.qbiDeduction > 0 && r.taxableBeforeQbi > 0) {
    out.push(`Includes a ${money(r.qbiDeduction)} qualified business income deduction, which assumes your 1099 work is a business you actively run.`);
  }
  if (r.netEarnings > data.socialSecurity.wageBase && r.owesSelfEmploymentTax) {
    out.push(`The Social Security part of self-employment tax stops at ${dollars(data.socialSecurity.wageBase)} of net earnings; this includes that. W-2 wages count toward the same limit.`);
  }
  return out;
}
