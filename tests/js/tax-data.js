// Merges a year's data/tax/<year>/ files into one object, the same way Pay.Core's TaxData.Load does for the page:
// each file's top-level sections side by side (sources.json supplies "sources"), without _comment or taxYear, and each
// states/<code>.json as states.<CODE>.
// Validation lives in the C# tests; this only reads.
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const taxRoot = fileURLToPath(new URL('../../data/tax/', import.meta.url));

export function loadTaxYear(year) {
  const merged = { taxYear: year };
  const states = {};
  const dir = join(taxRoot, String(year));
  const files = readdirSync(dir, { recursive: true })
    .map(String)
    .filter((f) => f.endsWith('.json'))
    .map((f) => f.replaceAll('\\', '/'))
    .sort();
  for (const file of files) {
    const sections = Object.entries(JSON.parse(readFileSync(join(dir, file), 'utf8')))
      .filter(([key]) => key !== '_comment' && key !== 'taxYear');
    if (file.startsWith('states/')) states[file.slice(7, -5).toUpperCase()] = Object.fromEntries(sections);
    else for (const [key, value] of sections) merged[key] = value;
  }
  merged.states = states;
  return merged;
}

/** What the no-tax-on-overtime page inlines: each filing year's income-tax sections and the current federal overtime multiple. */
export function overtimeDeductionData() {
  const pick = (d) => ({ incomeTaxRates: d.incomeTaxRates, standardDeduction: d.standardDeduction, overtimeDeduction: d.overtimeDeduction });
  return { years: { 2025: pick(loadTaxYear(2025)), 2026: pick(loadTaxYear(2026)) }, overtimeMultiplier: loadTaxYear(2026).overtime.multiplier };
}
