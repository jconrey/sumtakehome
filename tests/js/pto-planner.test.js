// Runs the time-off planner's JavaScript against the same vectors the C# tests use (data/test-vectors/pto-planner.json).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { planTimeOff, holidayDate, observed, easter, iso, HORIZON_DAYS } from '../../src/Pay.Web/wwwroot/js/calc/pto-planner.js';
import { loadTaxYear } from './tax-data.js';

const rules = loadTaxYear(2026).holidays;
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/pto-planner.json', import.meta.url)));
const tol = vectors.tolerance;
const close = (actual, expected, label) => assert.ok(Math.abs(actual - expected) <= tol, `${label}: expected ${expected}, got ${actual}`);

const assertBreaks = (got, want, label) => {
  assert.deepEqual(got.map((b) => [b.start, b.end, b.days, b.ptoDays]), want.map((b) => [b.start, b.end, b.days, b.ptoDays]), label);
  got.forEach((b, i) => {
    assert.deepEqual(b.holidays, want[i].holidays, `${label} ${b.start} holidays`);
    close(b.ptoHours, want[i].ptoHours, `${label} ${b.start} ptoHours`);
    if (want[i].balanceAfter === null) assert.equal(b.balanceAfter, null);
    else close(b.balanceAfter, want[i].balanceAfter, `${label} ${b.start} balanceAfter`);
  });
};

for (const { name, input, expected } of vectors.cases) {
  test(`pto planner: ${name}`, () => {
    const r = planTimeOff(input, rules);
    assert.equal(r.start, expected.start);
    assert.equal(r.end, expected.end);
    assert.deepEqual(r.holidays, expected.holidays);
    for (const key of ['paydays', 'candidates', 'daysOff', 'ptoDays']) assert.equal(r[key], expected[key], key);
    assertBreaks(r.breaks, expected.breaks, 'breaks');
    assertBreaks(r.ideas, expected.ideas, 'ideas');
    for (const key of ['ptoHours', 'accrued', 'lostToCap', 'forfeited', 'endBalance']) close(r[key], expected[key], key);
    assert.deepEqual(r.trace.map((s) => s.id), expected.trace.map((s) => s.id), 'trace ids');
    r.trace.forEach((s, i) => {
      assert.equal(s.source, expected.trace[i].source, `${s.id} source`);
      close(s.amount, expected.trace[i].amount, s.id);
    });
    assert.equal(r.days.length, HORIZON_DAYS);
    assert.equal(r.days.filter((d) => d.kind === 'pto').length, r.ptoDays);
    assert.equal(r.days.filter((d) => d.payday).length, r.paydays);
  });
}

test('pto planner: federal rules give OPM\'s published observed dates', () => {
  const opm = {
    2026: '2026-01-01 2026-01-19 2026-02-16 2026-05-25 2026-06-19 2026-07-03 2026-09-07 2026-10-12 2026-11-11 2026-11-26 2026-12-25',
    2027: '2027-01-01 2027-01-18 2027-02-15 2027-05-31 2027-06-18 2027-07-05 2027-09-06 2027-10-11 2027-11-11 2027-11-25 2027-12-24',
  };
  for (const [year, dates] of Object.entries(opm)) {
    const got = rules.federal.list.map((r) => iso(observed(holidayDate(rules, r, Number(year))))).sort();
    assert.deepEqual(got, dates.split(' '), year);
  }
});

test('pto planner: Easter', () => {
  assert.equal(iso(easter(2026)), '2026-04-05');
  assert.equal(iso(easter(2027)), '2027-03-28');
  assert.equal(iso(easter(2028)), '2028-04-16');
});
