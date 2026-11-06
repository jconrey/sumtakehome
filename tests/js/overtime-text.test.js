// Checks the overtime page wording in overtime-text.js against data/test-vectors/overtime-text.json, the same file the
// C# tests check OvertimeText.cs against, so live results read the same as the server render.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeOvertime } from '../../src/Pay.Web/wwwroot/js/calc/overtime.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/overtime-text.js';
import { mathRows, stepValue } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const overtime = JSON.parse(readFileSync(new URL('../../data/test-vectors/overtime.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/overtime-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`overtime text: ${c.overtimeCase}`, () => {
    const { input } = overtime.cases.find((o) => o.name === c.overtimeCase);
    const r = computeOvertime(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    const frequency = ['weekly', 'biweekly', 'semimonthly', 'monthly'].includes(input.frequency) ? input.frequency : 'weekly';
    assert.equal(text.answerText(r, rate, data), c.answer);
    assert.deepEqual(text.lines(r, rate, frequency, data), c.lines);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}

test('step values by format', () => {
  assert.equal(stepValue('hours', 45), '45 hours');
  assert.equal(stepValue('hours', 1), '1 hour');
  assert.equal(stepValue('hours', 42.5), '42.5 hours');
  assert.equal(stepValue('percent', 0.062), '6.2%');
  assert.equal(stepValue('money', 33.555), '$33.56');
});
