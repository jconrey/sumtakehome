// Runs the weighted overtime page's JavaScript against the same vectors the C# tests use
// (data/test-vectors/weighted-overtime.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeWeightedOvertime } from '../../src/Pay.Web/wwwroot/js/calc/weighted-overtime.js';
import { computeOvertime } from '../../src/Pay.Web/wwwroot/js/calc/overtime.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/weighted-overtime.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`weighted overtime: ${name}`, () => {
    const r = computeWeightedOvertime(input, data);
    for (const key of ['hoursWorked', 'overtimeHours']) close(r[key], expected[key], key, 1e-9);
    for (const key of ['regularRate', 'overtimeRate']) close(r[key], expected[key], key, 1e-6);
    for (const key of ['straightPay', 'overtimePremium', 'weeklyPay']) close(r[key], expected[key], key);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('weighted overtime: one rate matches the overtime calculator', () => {
  for (const [rate, hours] of [['22.37', '47'], ['25', '50'], ['19.99', '42.5']]) {
    const weighted = computeWeightedOvertime({ rows: [{ rate, hours }] }, data);
    const overtime = computeOvertime({ rate, hours, frequency: 'weekly' }, data);
    assert.equal(weighted.weeklyPay, overtime.weeklyPay, `${rate} × ${hours}`);
    assert.equal(weighted.overtimePremium, overtime.overtimePremium, `${rate} × ${hours} premium`);
  }
});
