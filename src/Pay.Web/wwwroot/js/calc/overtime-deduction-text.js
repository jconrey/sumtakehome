// What the no-tax-on-overtime page says about a result. Mirror of src/Pay.Web/Site/OvertimeDeductionText.cs; both are
// checked against data/test-vectors/overtime-deduction-text.json.
import { dollars, money, percent } from './paycheck-text.js';

export function answerText(r) {
  if (!r.eligible) return "Married couples filing separately can't take the overtime deduction: you have to file a joint return.";
  if (r.qualified === 0) return 'Enter your overtime to see your deduction.';
  if (r.deduction === 0) return `Your income is over the limit, so there's no overtime deduction on your ${r.year} return.`;
  return r.taxSaved > 0
    ? `You can deduct ${money(r.deduction)} of overtime on your ${r.year} return, which saves about ${money(r.taxSaved)} in federal income tax (${percent(r.marginalRate)} bracket).`
    : `You can deduct ${money(r.deduction)} of overtime on your ${r.year} return, but your income is under the standard deduction, so there's no federal income tax for it to save.`;
}

/** y: the year's sections ({ overtimeDeduction, ... }). */
export function lines(r, y) {
  const out = [['Qualified overtime (the extra half)', money(r.qualified)]];
  if (r.eligible) {
    out.push([`Up to the ${dollars(r.cap)} cap`, money(r.limited)]);
    if (r.reduction > 0) out.push([`Less for income over ${dollars(y.overtimeDeduction.phaseOutStart[r.status])}`, `−${money(r.reduction)}`]);
  }
  out.push(['Overtime deduction', money(r.deduction)], ['Federal income tax saved', money(r.taxSaved)]);
  return out;
}

export function notes(r) {
  if (r.deduction <= 0) return [];
  return [
    'Social Security and Medicare still come out of your overtime. The deduction lowers federal income tax only.',
    r.year >= 2026
      ? 'To get it in your paychecks instead of at tax time, include it in the Deductions Worksheet for Step 4(b) of a new Form W-4.'
      : `Claim it on Schedule 1-A with your ${r.year} return.`,
  ];
}
