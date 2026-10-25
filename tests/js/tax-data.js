// Merges a year's data/tax/<year>/ files into one object, the same way Pay.Core's TaxData.Load does for the page:
// each file's top-level sections side by side (sources.json supplies "sources"), without _comment or taxYear.
// Validation lives in the C# tests; this only reads.
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const taxRoot = fileURLToPath(new URL('../../data/tax/', import.meta.url));

export function loadTaxYear(year) {
  const merged = { taxYear: year };
  const dir = join(taxRoot, String(year));
  const files = readdirSync(dir, { recursive: true })
    .map(String)
    .filter((f) => f.endsWith('.json'))
    .map((f) => f.replaceAll('\\', '/'))
    .sort();
  for (const file of files) {
    for (const [key, value] of Object.entries(JSON.parse(readFileSync(join(dir, file), 'utf8')))) {
      if (key !== '_comment' && key !== 'taxYear') merged[key] = value;
    }
  }
  return merged;
}
