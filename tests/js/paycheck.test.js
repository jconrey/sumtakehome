// Runs the page JavaScript against the same vectors the C# tests use, with the same data/tax files merged the same way.
// If C# and JS ever disagree, one of the two test suites fails.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computePaycheck } from '../../src/Pay.Web/wwwroot/js/calc/paycheck.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/federal.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`federal: ${name}`, () => {
    const r = computePaycheck(input, data);
    for (const key of ['grossPay', 'overtimePay', 'incomeTax', 'socialSecurity', 'medicare', 'totalTax', 'takeHome', 'pretaxDeductions', 'stateIncomeTax', 'selfEmploymentTax', 'incomeTaxEstimate', 'setAside']) {
      close(r[key], expected[key], key);
    }
    close(r.setAsidePercent, expected.setAsidePercent, 'setAsidePercent', 0.0001);
    assert.equal(r.centsPerDollar, expected.centsPerDollar, 'centsPerDollar');
    assert.equal(r.overWageBase, expected.overWageBase, 'overWageBase');
    assert.equal(r.overAdditionalMedicare, expected.overAdditionalMedicare, 'overAdditionalMedicare');
    assert.deepEqual(r.programs.map((g) => g.id), expected.programs.map((g) => g.id), 'program ids');
    r.programs.forEach((g, i) => {
      close(g.amount, expected.programs[i].amount, `${g.id} amount`);
      assert.equal(g.overWageBase, expected.programs[i].overWageBase, `${g.id} overWageBase`);
    });
    close(r.programsTotal, expected.programsTotal, 'programsTotal');
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}
