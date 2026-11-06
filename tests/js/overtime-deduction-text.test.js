// Checks the no-tax-on-overtime page wording in overtime-deduction-text.js against
// data/test-vectors/overtime-deduction-text.json, the same file the C# tests check OvertimeDeductionText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeOvertimeDeduction } from '../../src/Pay.Web/wwwroot/js/calc/overtime-deduction.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/overtime-deduction-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { overtimeDeductionData } from './tax-data.js';

const data = overtimeDeductionData();
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const engine = JSON.parse(readFileSync(new URL('../../data/test-vectors/overtime-deduction.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/overtime-deduction-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`overtime deduction text: ${c.case}`, () => {
    const { input } = engine.cases.find((e) => e.name === c.case);
    const r = computeOvertimeDeduction(input, data);
    assert.equal(text.answerText(r), c.answer);
    assert.deepEqual(text.lines(r, data.years[r.year]), c.lines);
    assert.deepEqual(text.notes(r), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
