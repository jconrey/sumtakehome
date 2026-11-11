// Runs the PTO page's JavaScript against the same vectors the C# tests use (data/test-vectors/pto.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computePto } from '../../src/Pay.Web/wwwroot/js/calc/pto.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/pto.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`pto: ${name}`, () => {
    const r = computePto(input, data);
    for (const key of ['hoursWorkedPerYear', 'yearlyHours', 'perPaycheck', 'accrued', 'balance', 'yearlyDays', 'balanceDays']) close(r[key], expected[key], key, 1e-6);
    for (const key of ['startBalance', 'cap']) close(r[key], expected[key], key, 1e-9);
    for (const key of ['value', 'yearlyValue']) close(r[key], expected[key], key);
    for (const key of ['paychecksPerYear', 'paychecks', 'capped', 'paychecksToCap']) assert.equal(r[key], expected[key], key);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('pto: a year of paychecks adds the yearly allowance', () => {
  for (const frequency of ['weekly', 'biweekly', 'semimonthly', 'monthly']) {
    const r = computePto({ method: 'year', amount: '15', unit: 'days', hoursPerDay: '8', frequency, paychecks: String(data.payPeriods[frequency]) }, data);
    assert.ok(Math.abs(r.balance - r.yearlyHours) < 1e-9, frequency);
  }
});
