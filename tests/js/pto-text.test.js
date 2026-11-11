// Checks the PTO page wording in pto-text.js against data/test-vectors/pto-text.json, the same file the C# tests
// check PtoText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computePto } from '../../src/Pay.Web/wwwroot/js/calc/pto.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/pto-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const pto = JSON.parse(readFileSync(new URL('../../data/test-vectors/pto.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/pto-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`pto text: ${c.ptoCase}`, () => {
    const { input } = pto.cases.find((d) => d.name === c.ptoCase);
    const r = computePto(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    assert.equal(text.answerText(r), c.answer);
    assert.deepEqual(text.lines(r, rate, input.frequency), c.lines);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
