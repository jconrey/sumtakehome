// Checks the California overtime page wording in state-overtime-text.js against
// data/test-vectors/california-overtime-text.json, the same file the C# tests check StateOvertimeText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeStateOvertime } from '../../src/Pay.Web/wwwroot/js/calc/state-overtime.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/state-overtime-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const rule = data.stateOvertime.CA;
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const california = JSON.parse(readFileSync(new URL('../../data/test-vectors/california-overtime.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/california-overtime-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`California overtime text: ${c.caseName}`, () => {
    const { input } = california.cases.find((v) => v.name === c.caseName);
    const r = computeStateOvertime(input, rule, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    assert.equal(text.answerText(r), c.answer);
    assert.deepEqual(text.lines(r, rate, rule), c.lines);
    assert.deepEqual(text.notes(r, rule, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
