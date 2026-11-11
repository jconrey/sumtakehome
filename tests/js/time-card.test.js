// Runs the time card page's JavaScript against the same vectors the C# tests use (data/test-vectors/time-card.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeTimeCard, parseClock } from '../../src/Pay.Web/wwwroot/js/calc/time-card.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/time-card.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`time card: ${name}`, () => {
    const r = computeTimeCard(input, data);
    assert.equal(r.weeks, expected.weeks);
    assert.equal(r.roundMinutes, expected.roundMinutes);
    assert.equal(r.days.length, expected.days.length);
    r.days.forEach((d, i) => {
      const e = expected.days[i];
      for (const key of ['worked', 'incomplete', 'overnight', 'shortBreak', 'inMinutes', 'outMinutes']) assert.equal(d[key], e[key], `day ${i + 1} ${key}`);
      close(d.minutes, e.minutes, `day ${i + 1} minutes`, 1e-9);
    });
    assert.deepEqual(r.weekMinutes, expected.weekMinutes);
    close(r.totalMinutes, expected.totalMinutes, 'totalMinutes', 1e-9);
    for (const key of ['hoursWorked', 'regularHours', 'overtimeHours', 'overtimeRate']) close(r[key], expected[key], key, 1e-6);
    for (const key of ['regularPay', 'overtimePay', 'totalPay']) close(r[key], expected[key], key);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('time card: rounding increments are the regulation\'s', () => {
  assert.deepEqual(data.timeCard.rounding.minutes, [5, 6, 15]);
  assert.equal(data.timeCard.workweek.days, 7);
});

test('time card: clock parsing', () => {
  assert.equal(parseClock('00:00'), 0);
  assert.equal(parseClock('23:59'), 1439);
  assert.equal(parseClock(' 7:05 '), 425);
  assert.equal(parseClock('24:00'), null);
  assert.equal(parseClock('7:5'), null);
  assert.equal(parseClock(''), null);
  assert.equal(parseClock(undefined), null);
});
