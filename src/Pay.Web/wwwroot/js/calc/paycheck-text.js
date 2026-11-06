// What a paycheck page says about a result. Mirror of src/Pay.Web/Site/PaycheckText.cs and NumberText.cs; both are
// checked against data/test-vectors/paycheck-text.json. A state page passes its state's rules (data.states[code]); the
// national page passes none (federal only).

/**
 * Up to maxDecimals places, trailing zeros dropped, US grouping: 25, 33.33, 1,234.5. Halves round up by value as typed,
 * not as stored in binary: 19.055 shows 19.06. Negatives get a true minus sign (−20).
 */
export function formatNumber(v, maxDecimals) {
  const factor = 10 ** maxDecimals;
  const rounded = Math.sign(v) * Math.floor(Math.abs(v) * factor * (1 + 1e-12) + 0.5) / factor;
  const text = Math.abs(rounded).toLocaleString('en-US', { maximumFractionDigits: maxDecimals });
  return rounded < 0 ? `−${text}` : text;
}

/** Dollars and cents: $1,234.56, or −$12.30. */
export function money(v) {
  const rounded = Math.sign(v) * Math.floor(Math.abs(v) * 100 * (1 + 1e-12) + 0.5) / 100;
  const text = `$${Math.abs(rounded).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
  return rounded < 0 ? `−${text}` : text;
}

/** Whole dollars, for thresholds: $184,500. */
export const dollars = (v) => `$${formatNumber(v, 0)}`;

/** A rate as a percent, up to two decimals: 0.062 → 6.2%. */
export const percent = (rate) => `${formatNumber(rate * 100, 2)}%`;

const PERIOD_TEXT = { weekly: 'a week', biweekly: 'every two weeks', semimonthly: 'twice a month', monthly: 'a month' };
export const periodText = (frequency) => PERIOD_TEXT[frequency] ?? 'a week';

export const primaryLabel = (type) => (type === '1099' ? 'Set aside for taxes' : 'Take-home pay');

export const primaryText = (type, r) => money(type === '1099' ? r.setAside : r.takeHome);

/** "Texas has no state income tax." for a state that doesn't tax wages; empty otherwise. */
const stateSentence = (state) => (state?.method === 'none' ? ` ${state.name} has no state income tax.` : '');

export function answerText(type, frequency, r, state = null) {
  if (r.grossPay === 0) return 'Enter your pay to see your take-home pay.';
  const period = periodText(frequency);
  const taxes = state == null ? 'federal taxes' : 'taxes';
  if (type === '1099') {
    return `Nothing is withheld from 1099 pay, so from ${money(r.grossPay)} ${period} set aside about `
      + `${money(r.setAside)} for ${taxes}. That leaves ${money(r.takeHome)}.${stateSentence(state)}`;
  }
  // Where the rest goes besides taxes: "and $X to pre-tax deductions", or ", $X to … and $Y to …".
  const also = [];
  if (r.pretaxDeductions > 0) also.push(`${money(r.pretaxDeductions)} to pre-tax deductions`);
  for (const g of r.programs ?? []) if (g.amount > 0) also.push(`${money(g.amount)} to ${g.name}`);
  const rest = also.length === 0 ? ''
    : also.length === 1 ? ` and ${also[0]}`
      : `, ${also.slice(0, -1).join(', ')} and ${also.at(-1)}`;
  return `From ${money(r.grossPay)} ${period}, about ${money(r.totalTax)} goes to ${taxes}${rest}. `
    + `You take home ${money(r.takeHome)}.${stateSentence(state)}`;
}

/** "Federal taxes take 16¢ of each dollar." or "That's 19.3% of your pay."; empty with no pay. */
export function shareOfPayText(type, r, state = null) {
  if (r.grossPay === 0) return '';
  return type === '1099'
    ? `That's ${formatNumber(r.setAsidePercent, 1)}% of your pay.`
    : `${state == null ? 'Federal taxes' : 'Taxes'} take ${r.centsPerDollar}¢ of each dollar.`;
}

/** Result lines as [label, value]. */
export function lines(type, r, data, state = null) {
  const stateLine = state == null ? [] : [[`${state.name} income tax`, money(r.stateIncomeTax ?? 0)]];
  const out = [['Gross pay', money(r.grossPay)]];
  if (r.overtimePay > 0) out.push(['Overtime, included above', money(r.overtimePay)]);
  if (type === '1099') {
    out.push(
      ['Self-employment tax', money(r.selfEmploymentTax)],
      ['Income tax (estimate)', money(r.incomeTaxEstimate)],
      ...stateLine,
      ['Set aside', money(r.setAside)],
      ['Left after setting aside', money(r.takeHome)],
    );
    return out;
  }
  out.push(
    ['Federal income tax', money(r.incomeTax)],
    [`Social Security (${percent(data.socialSecurity.rate)})`, money(r.socialSecurity)],
    [`Medicare (${percent(data.medicare.rate)})`, money(r.medicare)],
    ...stateLine,
    ...(r.programs ?? []).map((g) => [`${g.name} (${percent(g.rate)})`, money(g.amount)]),
  );
  if (r.pretaxDeductions > 0) out.push(['Pre-tax deductions', money(r.pretaxDeductions)]);
  out.push(['Take-home pay', money(r.takeHome)]);
  return out;
}

/** What the estimate leaves out, for this result. */
export function notes(type, frequency, hourly, r, data, state = null) {
  const out = [state == null ? "Federal taxes only: state and local income taxes aren't included." : "Local taxes, if any, aren't included."];
  if (type === '1099') {
    if (r.overWageBase) out.push(`The Social Security part of self-employment tax stops at ${dollars(data.socialSecurity.wageBase)} of earnings for the year; this estimate includes that.`);
    if (r.overAdditionalMedicare) out.push(`Above ${dollars(data.medicare.additionalThreshold)} for the year there's also ${percent(data.medicare.additionalRate)} Additional Medicare tax, which isn't included.`);
    out.push("The qualified business income deduction, which can lower income tax, isn't included.");
    return out;
  }
  if (r.overWageBase) out.push(`Social Security stops once your pay for the year passes ${dollars(data.socialSecurity.wageBase)}; this estimate doesn't track pay so far this year.`);
  if (r.overAdditionalMedicare) out.push(`Above ${dollars(data.medicare.additionalThreshold)} for the year, employers also withhold ${percent(data.medicare.additionalRate)} Additional Medicare tax, which isn't included.`);
  for (const g of r.programs ?? []) {
    if (g.overWageBase) out.push(`${g.name} stops once your wages for the year pass ${dollars(g.wageBase)}; this estimate doesn't track pay so far this year.`);
  }
  if (hourly && (frequency === 'semimonthly' || frequency === 'monthly')) out.push("Hourly pay on a twice-a-month or monthly schedule is an average paycheck, since those periods don't hold whole weeks.");
  if (hourly && state?.hourlyNote) out.push(state.hourlyNote.text);
  return out;
}

/** A trace amount in its label's format: "6.2%", "45 hours" or "$1,234.56" (mirror of PaycheckText.StepValue). */
export function stepValue(format, amount) {
  if (format === 'percent') return percent(amount);
  if (format === 'hours') return `${formatNumber(amount, 2)} ${amount === 1 ? 'hour' : 'hours'}`;
  return money(amount);
}

/** "Show the math": each trace step's [label, formula, amount], in order, for any engine's result with a trace. */
export function mathRows(r, labels) {
  return r.trace.map((s) => {
    const l = labels.steps[s.id];
    return [l.label, l.formula, stepValue(l.format, s.amount)];
  });
}
