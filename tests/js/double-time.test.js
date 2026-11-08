// Runs the double time page's JavaScript against the same vectors the C# tests use (data/test-vectors/double-time.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeDoubleTime } from '../../src/Pay.Web/wwwroot/js/calc/double-time.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/double-time.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`double time: ${name}`, () => {
    const r = computeDoubleTime(input, data);
    for (const key of ['hoursWorked', 'regularHours', 'overtimeHours', 'doubleTimeHours']) close(r[key], expected[key], key, 1e-9);
    for (const key of ['overtimeRate', 'doubleTimeRate', 'averageHourly']) close(r[key], expected[key], key, 1e-6);
    for (const key of ['regularPay', 'overtimePay', 'doubleTimePay', 'totalPay']) close(r[key], expected[key], key);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('double time: the double-time rate is the California rule', () => {
  const r = computeDoubleTime({ rate: '10' }, data);
  assert.equal(r.doubleTimeRate, 10 * data.stateOvertime.CA.doubleTimeMultiplier);
  assert.equal(r.overtimeRate, 10 * data.overtime.multiplier);
});
