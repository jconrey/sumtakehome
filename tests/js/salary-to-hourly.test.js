// Runs the salary to hourly page's JavaScript against the same vectors the C# tests use
// (data/test-vectors/salary-to-hourly.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeSalaryToHourly, parsePer, PERS } from '../../src/Pay.Web/wwwroot/js/calc/salary-to-hourly.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/salary-to-hourly.json', import.meta.url)));

const close = (actual, expected, label, tol = vectors.tolerance) => {
  if (expected === null) assert.equal(actual, null, label);
  else assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);
};

for (const { name, input, expected } of vectors.cases) {
  test(`salary to hourly: ${name}`, () => {
    const r = computeSalaryToHourly(input, data);
    assert.equal(r.per, expected.per, 'per');
    for (const key of ['amount', 'hoursPerWeek', 'unpaidWeeks', 'weeksWorked', 'hoursPerYear']) close(r[key], expected[key], key, 1e-9);
    for (const key of ['hourlyRate', 'weeklyPay', 'biweeklyPay', 'semimonthlyPay', 'monthlyPay', 'yearlyPay', 'workedWeekPay']) close(r[key], expected[key], key);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
  });
}

test('salary to hourly: weeks in a year come from the pay periods', () => {
  const r = computeSalaryToHourly({ amount: '1', per: 'hour', hoursPerWeek: '1' }, data);
  assert.equal(r.hoursPerYear, data.payPeriods.weekly);
});

test('salary to hourly: hourly to salary and back round-trips', () => {
  for (const rate of [15, 22.5, 31.25]) {
    const { yearlyPay } = computeSalaryToHourly({ amount: rate, per: 'hour', hoursPerWeek: 40 }, data);
    assert.equal(computeSalaryToHourly({ amount: yearlyPay, per: 'year', hoursPerWeek: 40 }, data).hourlyRate, rate);
  }
});

test('salary to hourly: query names', () => {
  for (const per of PERS) assert.equal(parsePer(per), per);
  assert.equal(parsePer('decade'), 'year');
});
