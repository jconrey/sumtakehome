// Checks the double time page wording in double-time-text.js against data/test-vectors/double-time-text.json, the
// same file the C# tests check DoubleTimeText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeDoubleTime } from '../../src/Pay.Web/wwwroot/js/calc/double-time.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/double-time-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const doubleTime = JSON.parse(readFileSync(new URL('../../data/test-vectors/double-time.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/double-time-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`double time text: ${c.doubleTimeCase}`, () => {
    const { input } = doubleTime.cases.find((d) => d.name === c.doubleTimeCase);
    const r = computeDoubleTime(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    assert.equal(text.answerText(r, rate), c.answer);
    assert.deepEqual(text.lines(r, rate), c.lines);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
