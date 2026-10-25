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

/** Tentative yearly amount from the annual table: C + D × (amount − A) for the row where amount ≥ A. */
export function annualTableTax(data, status, adjusted) {
  const rows = data.withholding.schedules[STATUS_KEYS[status] ?? 'single'];
  const [atLeast, tentative, rate] = rows.filter((r) => adjusted >= r[0]).at(-1);
  return tentative + rate * (adjusted - atLeast);
}

/**
 * @param {{type:'w2'|'1099', pay:number|string, frequency:'weekly'|'biweekly'|'semimonthly'|'monthly', status:'single'|'married'|'headOfHousehold'}} input
 * @param {object} data the year's merged tax data (TaxTables.ClientJson)
 */
export function computePaycheck(input, data) {
  const n = Number(input.pay);
  const pay = Number.isFinite(n) && n > 0 ? n : 0;
  const periods = data.payPeriods[input.frequency] ?? data.payPeriods.weekly;
  const status = STATUS_KEYS[input.status] ?? 'single';
  const annual = pay * periods;
  const base = {
    incomeTax: null, socialSecurity: null, medicare: null, totalTax: null, centsPerDollar: null,
    selfEmploymentTax: null, incomeTaxEstimate: null, setAside: null, setAsidePercent: null,
    overWageBase: annual > data.socialSecurity.wageBase,
    overAdditionalMedicare: annual > data.medicare.additionalThreshold,
  };

  if (input.type !== '1099') {
    const adjusted = Math.max(0, annual - data.withholding.line1g[status]);
    const incomeTax = roundHalfUp(annualTableTax(data, status, adjusted) / periods, 0);
    const socialSecurity = roundHalfUp(pay * data.socialSecurity.rate, 2);
    const medicare = roundHalfUp(pay * data.medicare.rate, 2);
    const totalTax = roundHalfUp(incomeTax + socialSecurity + medicare, 2);
    return {
      ...base, incomeTax, socialSecurity, medicare, totalTax,
      centsPerDollar: pay > 0 ? roundHalfUp(totalTax / pay * 100, 0) : null,
      takeHome: roundHalfUp(pay - totalTax, 2),
    };
  }

  const se = data.selfEmployment;
  const seBase = annual * se.netEarningsFactor;
  const seAnnual = Math.min(seBase, data.socialSecurity.wageBase) * se.socialSecurityRate + seBase * se.medicareRate;
  const taxable = Math.max(0, annual - seAnnual * se.deductibleShare - data.withholding.line1g[status]);
  const selfEmploymentTax = roundHalfUp(seAnnual / periods, 2);
  const incomeTaxEstimate = roundHalfUp(annualTableTax(data, status, taxable) / periods, 2);
  const setAside = roundHalfUp(selfEmploymentTax + incomeTaxEstimate, 2);
  return {
    ...base, selfEmploymentTax, incomeTaxEstimate, setAside,
    setAsidePercent: pay > 0 ? setAside / pay * 100 : null,
    takeHome: roundHalfUp(pay - setAside, 2),
  };
}
