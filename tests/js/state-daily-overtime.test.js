// Runs the Alaska, Nevada and Colorado overtime pages' JavaScript against the same vectors the C# tests use
// (data/test-vectors/state-overtime.json and state-overtime-text.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeStateOvertime, hasDoubleTime } from '../../src/Pay.Web/wwwroot/js/calc/state-overtime.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/state-overtime-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/state-overtime.json', import.meta.url)));
const textVectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/state-overtime-text.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) =>
  assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);

for (const { name, input, expected } of vectors.cases) {
  test(`state daily overtime: ${name}`, () => {
    const r = computeStateOvertime(input, data.stateOvertime[input.state], data);
    assert.equal(r.seventhDay, expected.seventhDay, 'seventhDay');
    assert.equal(r.dailyOvertimeApplies, expected.dailyOvertimeApplies, 'dailyOvertimeApplies');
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

test('state daily overtime: only California has double time', () => {
  for (const code of ['AK', 'NV', 'CO']) assert.equal(hasDoubleTime(data.stateOvertime[code]), false, code);
  assert.equal(hasDoubleTime(data.stateOvertime.CA), true);
});

for (const c of textVectors.cases) {
  test(`state daily overtime text: ${c.caseName}`, () => {
    const { input } = vectors.cases.find((v) => v.name === c.caseName);
    const rule = data.stateOvertime[input.state];
    const r = computeStateOvertime(input, rule, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    assert.equal(text.answerText(r), c.answer);
    assert.deepEqual(text.lines(r, rate, rule), c.lines);
    assert.deepEqual(text.notes(r, rule, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
