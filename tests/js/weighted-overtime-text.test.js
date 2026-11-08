// Checks the weighted overtime page wording in weighted-overtime-text.js against
// data/test-vectors/weighted-overtime-text.json, the same file the C# tests check WeightedOvertimeText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeWeightedOvertime } from '../../src/Pay.Web/wwwroot/js/calc/weighted-overtime.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/weighted-overtime-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const weighted = JSON.parse(readFileSync(new URL('../../data/test-vectors/weighted-overtime.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/weighted-overtime-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`weighted overtime text: ${c.weightedCase}`, () => {
    const { input } = weighted.cases.find((w) => w.name === c.weightedCase);
    const r = computeWeightedOvertime(input, data);
    assert.equal(text.answerText(r, data), c.answer);
    assert.deepEqual(text.lines(r, data), c.lines);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
