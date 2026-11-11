// Checks the salary to hourly page wording in salary-to-hourly-text.js against
// data/test-vectors/salary-to-hourly-text.json, the same file the C# tests check SalaryToHourlyText.cs against.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { computeSalaryToHourly } from '../../src/Pay.Web/wwwroot/js/calc/salary-to-hourly.js';
import * as text from '../../src/Pay.Web/wwwroot/js/calc/salary-to-hourly-text.js';
import { mathRows } from '../../src/Pay.Web/wwwroot/js/calc/paycheck-text.js';
import { loadTaxYear } from './tax-data.js';

const data = loadTaxYear(2026);
const labels = JSON.parse(readFileSync(new URL('../../src/Pay.Web/Site/TraceLabels.json', import.meta.url)));
const salary = JSON.parse(readFileSync(new URL('../../data/test-vectors/salary-to-hourly.json', import.meta.url)));
const vectors = JSON.parse(readFileSync(new URL('../../data/test-vectors/salary-to-hourly-text.json', import.meta.url)));

for (const c of vectors.cases) {
  test(`salary to hourly text: ${c.salaryCase}`, () => {
    const { input } = salary.cases.find((d) => d.name === c.salaryCase);
    const r = computeSalaryToHourly(input, data);
    assert.deepEqual(text.primary(r), c.primary);
    assert.equal(text.answerText(r), c.answer);
    assert.deepEqual(text.lines(r), c.lines);
    assert.deepEqual(text.notes(r, data), c.notes);
    assert.equal(mathRows(r, labels).length, r.trace.length);
  });
}
