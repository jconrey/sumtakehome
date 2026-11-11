// Checks the time card page wording in time-card-text.js against data/test-vectors/time-card-text.json, the same file
// the C# tests check TimeCardText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeTimeCard } from '../../src/Pay.Web/wwwroot/js/calc/time-card.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/time-card-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const timeCard = JSON.parse(readFileSync(new URL('../../data/test-vectors/time-card.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/time-card-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`time card text: ${c.timeCardCase}`, () => {
    const { input } = timeCard.cases.find((d) => d.name === c.timeCardCase);
    const r = computeTimeCard(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    assert.equal(text.answerText(r, rate), c.answer);
    assert.deepEqual(text.lines(r, rate, data), c.lines);
    assert.deepEqual(text.dayRows(r), c.dayRows);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}

test('time card text: clock and time of day', () => {
  assert.equal(text.clock(0), '0:00');
  assert.equal(text.clock(45), '0:45');
  assert.equal(text.clock(60000), '1,000:00');
  assert.equal(text.timeOfDay(0), '12:00 AM');
  assert.equal(text.timeOfDay(720), '12:00 PM');
  assert.equal(text.timeOfDay(1439), '11:59 PM');
  assert.equal(text.timeOfDay(1830), '6:30 AM (next day)');
});

test('time card text: day totals', () => {
  const { input } = timeCard.cases.find((d) => d.name === "A day with only a clock-in isn't counted");
  const r = computeTimeCard(input, data);
  assert.deepEqual(r.days.slice(0, 3).map(text.dayTotal), ['', 'Enter both times to count this day.', '8:00 (8 hours)']);
});
