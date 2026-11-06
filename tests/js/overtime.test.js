// Runs the overtime page's JavaScript against the same vectors the C# tests use (data/test-vectors/overtime.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeOvertime } from '../../src/Pay.Web/wwwroot/js/calc/overtime.js';
import { computePaycheck } from '../../src/Pay.Web/wwwroot/js/calc/paycheck.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/overtime.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`overtime: ${name}`, () => {
    const r = computeOvertime(input, data);
    for (const key of ['regularHours', 'overtimeHours', 'multiplier']) close(r[key], expected[key], key, 1e-9);
    for (const key of ['overtimeRate', 'averageHourly']) close(r[key], expected[key], key, 1e-6);
    for (const key of ['regularPay', 'overtimePay', 'overtimePremium', 'weeklyPay', 'perPaycheck', 'yearlyPay']) {
      close(r[key], expected[key], key);
    }
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('overtime: per paycheck matches the paycheck calculator gross pay', () => {
  for (const [rate, hours, frequency] of [['22.50', '45', 'biweekly'], ['22.37', '47', 'semimonthly'], ['18', '50', 'monthly']]) {
    const overtime = computeOvertime({ rate, hours, frequency }, data);
    const paycheck = computePaycheck({ type: 'w2', pay: 0, frequency, status: 'single', hourly: { rate, hoursPerWeek: hours } }, data);
    assert.equal(overtime.perPaycheck, paycheck.grossPay, `${rate} × ${hours}, ${frequency}`);
  }
});
