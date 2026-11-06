// Runs the no-tax-on-overtime page's JavaScript against the same vectors the C# tests use
// (data/test-vectors/overtime-deduction.json), with the year files merged the same way the page gets them.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeOvertimeDeduction } from '../../src/Pay.Web/wwwroot/js/calc/overtime-deduction.js';
import { overtimeDeductionData } from './tax-data.js';

const data = overtimeDeductionData();
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/overtime-deduction.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) =>
  assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);

for (const { name, input, expected } of vectors.cases) {
  test(`overtime deduction: ${name}`, () => {
    const r = computeOvertimeDeduction(input, data);
    assert.equal(r.year, expected.year, 'year');
    assert.equal(r.status, expected.status, 'status');
    assert.equal(r.eligible, expected.eligible, 'eligible');
    for (const key of ['qualified', 'cap', 'limited', 'reduction', 'deduction', 'standardDeduction', 'taxableBefore',
      'taxableAfter', 'taxBefore', 'taxAfter', 'taxSaved']) {
      close(r[key], expected[key], key);
    }
    close(r.marginalRate, expected.marginalRate, 'marginalRate', 1e-9);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}
