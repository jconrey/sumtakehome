// Runs the 1099 tax calculator's JavaScript against the same vectors the C# tests use
// (data/test-vectors/contractor-tax.json), with the 2026 files merged the same way the page gets them.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeContractorTax } from '../../src/Pay.Web/wwwroot/js/calc/contractor-tax.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/contractor-tax.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) =>
  assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);

for (const { name, input, expected } of vectors.cases) {
  test(`1099 tax: ${name}`, () => {
    const r = computeContractorTax(input, data);
    assert.equal(r.status, expected.status, 'status');
    for (const key of ['owesSelfEmploymentTax', 'qbiEstimated', 'estimatedPaymentsRequired']) assert.equal(r[key], expected[key], key);
    for (const key of ['income', 'expenses', 'netProfit', 'netEarnings', 'seSocialSecurity', 'seMedicare', 'selfEmploymentTax',
      'seDeduction', 'agi', 'standardDeduction', 'taxableBeforeQbi', 'qbi', 'qbiDeduction', 'taxableIncome', 'incomeTax',
      'additionalMedicareTax', 'totalTax', 'quarterly', 'currentYearSafeHarbor', 'leftAfterTax']) {
      close(r[key], expected[key], key);
    }
    close(r.marginalRate, expected.marginalRate, 'marginalRate', 1e-9);
    if (expected.setAsidePercent === null) assert.equal(r.setAsidePercent, null, 'setAsidePercent');
    else close(r.setAsidePercent, expected.setAsidePercent, 'setAsidePercent', 1e-6);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}
