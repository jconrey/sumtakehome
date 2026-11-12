// Checks the time-off planner wording in pto-planner-text.js against data/test-vectors/pto-planner-text.json, the same
// file the C# tests check PlannerText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { planTimeOff } from '../../src/Pay.Web/wwwroot/js/calc/pto-planner.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/pto-planner-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const rules = loadTaxYear(2026).holidays;
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const plans = JSON.parse(readFileSync(new URL('../../data/test-vectors/pto-planner.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/pto-planner-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`pto planner text: ${c.plannerCase}`, () => {
    const { input } = plans.cases.find((d) => d.name === c.plannerCase);
    const r = planTimeOff(input, rules);
    const hpd = Number(input.hoursPerDay) > 0 ? Number(input.hoursPerDay) : 0;
    assert.equal(text.answer(r, hpd), c.answer);
    assert.deepEqual(text.breakRows(r), c.breakRows);
    assert.deepEqual(text.ideaRows(r).slice(0, c.ideaRows.length), c.ideaRows);
    assert.deepEqual(text.holidayRows(r).slice(0, c.holidayRows.length), c.holidayRows);
    assert.deepEqual(text.notes(r, hpd), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
