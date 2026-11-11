// The paycheck engine in JavaScript: federal taxes on one paycheck (computePaycheck).
// Mirror of src/Pay.Core/PaycheckTaxCalculator.cs; both are checked against data/test-vectors/federal.json.
// The tax figures come from the data/tax/<year>/ files, merged by Pay.Core's TaxData and inlined in the page by the server.
// Copied from SumTakeoff's taxes.js (the engine only; that file's Spanish page text and wiring stay there).

const STATUS_KEYS = { single: 'single', married: 'married', headOfHousehold: 'headOfHousehold' };

/** Halves round up (Pub 15-T: 50 cents and over to the next dollar), with a nudge for binary noise. */
export function roundHalfUp(v, places) {
  const factor = 10 ** places;
  return Math.sign(v) * Math.floor(Math.abs(v) * factor * (1 + 1e-12) + 0.5) / factor;
}

/** Negative, blank or non-numeric input counts as zero (mirror of Units.NonNegative). */
function nonNegative(v) {
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

/** The Pub 15-T schedules for a Form W-4 whose Step 2 box is checked or not. */
function schedulesFor(data, step2Checked) {
  return step2Checked ? data.withholding.step2Checked : data.withholding.standard;
}

/** The annual table row for the amount, [A at least, C tentative amount, D rate]: the last row whose A it reaches. */
function tableRow(data, status, adjusted, step2Checked = false) {
  const rows = schedulesFor(data, step2Checked).schedules[STATUS_KEYS[status] ?? 'single'];
  return rows.filter((r) => adjusted >= r[0]).at(-1);
}

/** Tentative yearly amount from the annual table: C + D × (amount − A) for the row where amount ≥ A. */
export function annualTableTax(data, status, adjusted, step2Checked = false) {
  const [atLeast, tentative, rate] = tableRow(data, status, adjusted, step2Checked);
  return tentative + rate * (adjusted - atLeast);
}

/**
 * Self-employment tax on a year's net profit, before any rounding: net earnings (net profit × the share subject to the
 * tax) and its Social Security part (up to the wage base) and Medicare part, both zero when net earnings are under the
 * minimum (Schedule SE line 4c). Shared with the 1099 tax calculator. Mirror of SelfEmploymentTax.Figure.
 */
export function selfEmploymentFigures(netProfit, data) {
  const se = data.selfEmployment;
  const netEarnings = Math.max(0, netProfit) * se.netEarningsFactor;
  const owes = netEarnings >= se.minimumNetEarnings.amount;
  const socialSecurity = owes ? Math.min(netEarnings, data.socialSecurity.wageBase) * se.socialSecurityRate : 0;
  const medicare = owes ? netEarnings * se.medicareRate : 0;
  return { netEarnings, owes, socialSecurity, medicare, total: socialSecurity + medicare };
}

/** One step of "Show the math": id (labels live in TraceLabels.json), amount, and its source key or null. */
const step = (id, amount, source = null) => ({ id, amount, source });

/**
 * The state's income tax for the period, as a trace step citing the state's source; null with no state. Method "none"
 * is zero. Mirror of PaycheckTaxCalculator.StateTax.
 */
function stateTax(input, data) {
  if (input.state == null) return null;
  const rules = data.states?.[input.state];
  if (!rules) throw new Error(`No ${data.taxYear} tax data for state ${input.state}.`);
  if (rules.method === 'none') return step('state.incomeTax', 0, rules.source);
  throw new Error(`State method ${rules.method} (${input.state}) isn't built yet.`);
}

/** Worksheet 1A lines 2b-2g as trace steps: the row's A, C and D, and C + D × (amount − A). */
function tableSteps(prefix, [atLeast, tentative, rate], adjusted) {
  return [
    step(`${prefix}.bracketStart`, atLeast, 'p15t'),
    step(`${prefix}.bracketBase`, tentative, 'p15t'),
    step(`${prefix}.bracketRate`, rate, 'p15t'),
    step(`${prefix}.annualTentative`, tentative + rate * (adjusted - atLeast), 'p15t'),
  ];
}

/**
 * Form W-4 entries (W-2 only), as written on the form: step3, step4a and step4b are yearly, step4c is per pay period.
 * @typedef {{step2?:boolean, step3?:number|string, step4a?:number|string, step4b?:number|string, step4c?:number|string}} W4
 */

/**
 * Pay for the period, and its overtime part (null unless an hourly employee). Hourly: the week's pay, with hours past
 * the overtime threshold at the overtime multiple for an employee, times the weeks in a year over the pay periods,
 * rounded to the cent. Mirror of PaycheckTaxCalculator.GrossPay.
 */
function grossPay(input, periods, data) {
  const h = input.hourly;
  if (h == null) {
    if (input.annualPay != null) return { pay: roundHalfUp(nonNegative(input.annualPay) / periods, 2), overtimePay: null };
    return { pay: nonNegative(input.pay), overtimePay: null };
  }
  const rate = nonNegative(h.rate);
  const hours = nonNegative(h.hoursPerWeek);
  const weeks = data.payPeriods.weekly;
  if (input.type === '1099') return { pay: roundHalfUp(rate * hours * weeks / periods, 2), overtimePay: null };
  const overtimeHours = Math.max(0, hours - data.overtime.weeklyHoursThreshold);
  const overtimeWeekly = rate * data.overtime.multiplier * overtimeHours;
  const weekly = rate * (hours - overtimeHours) + overtimeWeekly;
  return { pay: roundHalfUp(weekly * weeks / periods, 2), overtimePay: roundHalfUp(overtimeWeekly * weeks / periods, 2) };
}

/**
 * Pre-tax payroll deductions per paycheck (W-2 only). Which taxes each one lowers comes from data.pretax.
 * @typedef {{k401?:number|string, hsa?:number|string, section125?:number|string}} Pretax
 */

/**
 * @param {{type:'w2'|'1099', pay:number|string, frequency:'weekly'|'biweekly'|'semimonthly'|'monthly', status:'single'|'married'|'headOfHousehold', w4?:W4, pretax?:Pretax, hourly?:{rate:number|string, hoursPerWeek:number|string}}} input
 *   hourly replaces pay: an hourly rate and the hours in a typical week. annualPay (number|string) replaces pay with
 *   pay for the year, divided by the pay periods; hourly wins if both are given. state ('TX') adds that state's
 *   income tax.
 * @param {object} data the year's merged tax data (TaxTables.ClientJson)
 */
export function computePaycheck(input, data) {
  const periods = data.payPeriods[input.frequency] ?? data.payPeriods.weekly;
  const { pay, overtimePay } = grossPay(input, periods, data);
  const status = STATUS_KEYS[input.status] ?? 'single';
  let annual = pay * periods;
  const base = {
    grossPay: pay, overtimePay,
    incomeTax: null, socialSecurity: null, medicare: null, totalTax: null, centsPerDollar: null, pretaxDeductions: null,
    stateIncomeTax: null, programs: [], programsTotal: null,
    selfEmploymentTax: null, incomeTaxEstimate: null, setAside: null, setAsidePercent: null,
    overWageBase: annual > data.socialSecurity.wageBase,
    overAdditionalMedicare: annual > data.medicare.additionalThreshold,
  };
  const trace = [step('gross.pay', pay)];
  const state = stateTax(input, data);
  if (state) base.stateIncomeTax = state.amount;
  if (overtimePay != null) trace.push(step('gross.overtime', overtimePay, 'dol-overtime'));

  if (input.type !== '1099') {
    const d = input.pretax ?? {};
    const entered = ['k401', 'hsa', 'section125'].map((k) => ({ amount: nonNegative(d[k]), exempt: data.pretax[k] }));
    const sum = (list) => list.reduce((s, e) => s + e.amount, 0);
    const deducted = Math.min(pay, sum(entered));
    const incomeWages = pay - Math.min(pay, sum(entered.filter((e) => e.exempt.incomeTax)));
    const ficaWages = pay - Math.min(pay, sum(entered.filter((e) => e.exempt.socialSecurityMedicare)));
    base.overWageBase = ficaWages * periods > data.socialSecurity.wageBase;
    base.overAdditionalMedicare = ficaWages * periods > data.medicare.additionalThreshold;
    annual = incomeWages * periods; // Worksheet 1A lines 1a-1c

    const w4 = input.w4 ?? {};
    const step2 = w4.step2 === true;
    // Worksheet 1A lines 1c-1i: the Adjusted Annual Wage Amount.
    const adjusted = Math.max(0, annual + nonNegative(w4.step4a)
      - (nonNegative(w4.step4b) + schedulesFor(data, step2).line1g[status]));
    // Lines 2a-2h, then 3a-3c: the tentative amount per period less the Step 3 credits per period.
    const tentative = annualTableTax(data, status, adjusted, step2) / periods;
    const afterCredits = Math.max(0, tentative - nonNegative(w4.step3) / periods);
    // Lines 4a-4b: round the tax for the period (Pub 15-T "Rounding"), then add the extra the employee asked for.
    const incomeTax = roundHalfUp(afterCredits, 0) + roundHalfUp(nonNegative(w4.step4c), 2);
    const socialSecurity = roundHalfUp(ficaWages * data.socialSecurity.rate, 2);
    const medicare = roundHalfUp(ficaWages * data.medicare.rate, 2);
    const totalTax = roundHalfUp(incomeTax + socialSecurity + medicare + (state?.amount ?? 0), 2);
    // State payroll programs: each on pay less the deductions it excludes.
    const programs = [];
    const programSteps = [];
    for (const g of input.state != null ? data.states[input.state].programs ?? [] : []) {
      const excluded = entered.filter((e, i) => g.wages.excludes.includes(['k401', 'hsa', 'section125'][i]));
      const wages = pay - Math.min(pay, sum(excluded));
      const share = g.employeeShare ?? 1;
      const amount = roundHalfUp(wages * g.rate * share, 2);
      programs.push({
        id: g.id, name: g.name, rate: g.rate * share, amount, wageBase: g.wageBase ?? null,
        overWageBase: g.wageBase != null && wages * periods > g.wageBase,
      });
      programSteps.push(step(`program.${g.id}.wages`, wages, g.source), step(`program.${g.id}.amount`, amount, g.source));
    }
    const programsTotal = roundHalfUp(programs.reduce((s, g) => s + g.amount, 0), 2);
    const takeHome = roundHalfUp(pay - deducted - totalTax - programsTotal, 2);
    trace.push(
      step('pretax.deductions', deducted),
      step('federal.wages', incomeWages, 'p15t'),
      step('federal.annualWages', annual, 'p15t'),
      step('federal.step4a', nonNegative(w4.step4a), 'p15t'),
      step('federal.step4b', nonNegative(w4.step4b), 'p15t'),
      step('federal.line1g', schedulesFor(data, step2).line1g[status], 'p15t'),
      step('federal.adjustedAnnual', adjusted, 'p15t'),
      ...tableSteps('federal', tableRow(data, status, adjusted, step2), adjusted),
      step('federal.tentative', tentative, 'p15t'),
      step('federal.step3PerPeriod', nonNegative(w4.step3) / periods, 'p15t'),
      step('federal.afterCredits', afterCredits, 'p15t'),
      step('federal.rounded', roundHalfUp(afterCredits, 0), 'p15t'),
      step('federal.step4c', roundHalfUp(nonNegative(w4.step4c), 2), 'p15t'),
      step('federal.withholding', incomeTax, 'p15t'),
      step('fica.wages', ficaWages, 'p15'),
      step('fica.socialSecurity', socialSecurity, 'p15'),
      step('fica.medicare', medicare, 'p15'),
      ...(state ? [state] : []),
      ...programSteps,
      step('total.taxes', totalTax),
      step('total.takeHome', takeHome),
    );
    return {
      ...base, incomeTax, socialSecurity, medicare, totalTax,
      centsPerDollar: pay > 0 ? roundHalfUp(totalTax / pay * 100, 0) : null,
      pretaxDeductions: roundHalfUp(deducted, 2),
      takeHome,
      trace,
      programs,
      programsTotal,
    };
  }

  const se = data.selfEmployment;
  const figures = selfEmploymentFigures(annual, data);
  const seAnnual = figures.total;
  const taxable = Math.max(0, annual - seAnnual * se.deductibleShare - data.withholding.standard.line1g[status]);
  const selfEmploymentTax = roundHalfUp(seAnnual / periods, 2);
  const incomeTaxEstimate = roundHalfUp(annualTableTax(data, status, taxable) / periods, 2);
  const setAside = roundHalfUp(selfEmploymentTax + incomeTaxEstimate + (state?.amount ?? 0), 2);
  const takeHome = roundHalfUp(pay - setAside, 2);
  trace.push(
    step('se.annualNet', annual, 'tc554'),
    step('se.base', figures.netEarnings, 'tc554'),
    step('se.socialSecurity', figures.socialSecurity, 'tc554'),
    step('se.medicare', figures.medicare, 'tc554'),
    step('se.annual', seAnnual, 'tc554'),
    step('se.perPeriod', selfEmploymentTax, 'tc554'),
    step('income.deductibleHalf', seAnnual * se.deductibleShare, 'tc554'),
    step('income.line1g', data.withholding.standard.line1g[status], 'p15t'),
    step('income.adjustedAnnual', taxable, 'p15t'),
    ...tableSteps('income', tableRow(data, status, taxable), taxable),
    step('income.perPeriod', incomeTaxEstimate, 'p15t'),
    ...(state ? [state] : []),
    step('total.setAside', setAside),
    step('total.takeHome', takeHome),
  );
  return {
    ...base, selfEmploymentTax, incomeTaxEstimate, setAside,
    setAsidePercent: pay > 0 ? setAside / pay * 100 : null,
    takeHome,
    trace,
  };
}
