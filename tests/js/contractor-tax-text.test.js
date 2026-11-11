// Checks the 1099 tax calculator wording in contractor-tax-text.js against data/test-vectors/contractor-tax-text.json,
// the same file the C# tests check ContractorTaxText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeContractorTax } from '../../src/Pay.Web/wwwroot/js/calc/contractor-tax.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/contractor-tax-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const engine = JSON.parse(readFileSync(new URL('../../data/test-vectors/contractor-tax.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/contractor-tax-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`1099 tax text: ${c.case}`, () => {
    const { input } = engine.cases.find((e) => e.name === c.case);
    const r = computeContractorTax(input, data);
    assert.equal(text.answerText(r, data.taxYear), c.answer);
    assert.deepEqual(text.lines(r), c.lines);
    assert.deepEqual(text.schedule(r, data), c.schedule);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
