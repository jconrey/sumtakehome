// Checks the page wording in paycheck-text.js against data/test-vectors/paycheck-text.json, the same file the C# tests
// check PaycheckText.cs against, so live results read the same as the server render.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computePaycheck } from '../../src/Pay.Web/wwwroot/js/calc/paycheck.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const federal = JSON.parse(readFileSync(new URL('../../data/test-vectors/federal.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/paycheck-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`text: ${c.federalCase}`, () => {
    const { input } = federal.cases.find((f) => f.name === c.federalCase);
    const r = computePaycheck(input, data);
    const type = input.type === '1099' ? '1099' : 'w2';
    const state = c.state ? data.states[c.state] : null;
    assert.equal(text.primaryLabel(type), c.primaryLabel);
    assert.equal(text.primaryText(type, r), c.primary);
    assert.equal(text.answerText(type, input.frequency, r, state), c.answer);
    assert.equal(text.shareOfPayText(type, r, state), c.shareOfPay);
    assert.deepEqual(text.lines(type, r, data, state), c.lines);
    assert.deepEqual(text.notes(type, input.frequency, c.hourly, r, data, state), c.notes);
    assert.equal(text.mathRows(r, labels).length, r.trace.length);
  });
}

test('number text', () => {
  assert.equal(text.formatNumber(19.055, 2), '19.06');
  assert.equal(text.formatNumber(-20, 0), '−20');
  assert.equal(text.money(1234.5), '$1,234.50');
  assert.equal(text.money(-12.3), '−$12.30');
  assert.equal(text.dollars(184500), '$184,500');
  assert.equal(text.percent(0.0145), '1.45%');
  assert.equal(text.percent(0.12), '12%');
});
