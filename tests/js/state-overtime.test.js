// Runs the California overtime page's JavaScript against the same vectors the C# tests use
// (data/test-vectors/california-overtime.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeStateOvertime } from '../../src/Pay.Web/wwwroot/js/calc/state-overtime.js';
import { computeOvertime } from '../../src/Pay.Web/wwwroot/js/calc/overtime.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const rule = data.stateOvertime.CA;
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/california-overtime.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) =>
  assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);

for (const { name, input, expected } of vectors.cases) {
  test(`California overtime: ${name}`, () => {
    const r = computeStateOvertime(input, rule, data);
    assert.equal(r.seventhDay, expected.seventhDay, 'seventhDay');
    assert.equal(r.days.length, expected.days.length, 'days');
    r.days.forEach((d, i) => {
      for (const key of ['regular', 'overtime', 'doubleTime']) close(d[key], expected.days[i][key], `day ${i + 1} ${key}`, 1e-9);
    });
    for (const key of ['hoursWorked', 'regularHours', 'overtimeHours', 'doubleTimeHours', 'weeklyOvertimeHours']) {
      close(r[key], expected[key], key, 1e-9);
    }
    for (const key of ['overtimeRate', 'doubleTimeRate']) close(r[key], expected[key], key, 1e-6);
    for (const key of ['regularPay', 'overtimePay', 'doubleTimePay', 'weeklyPay', 'federalPay', 'stateExtra']) {
      close(r[key], expected[key], key);
    }
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('California overtime: federal pay matches the overtime calculator', () => {
  for (const [rate, hours] of [[22.37, 47], [25, 40]]) {
    const state = computeStateOvertime({ rate, days: Array(5).fill(hours / 5) }, rule, data);
    const federal = computeOvertime({ rate, hours, frequency: 'weekly' }, data);
    assert.equal(state.federalPay, federal.weeklyPay, `${rate} × ${hours}`);
  }
});
