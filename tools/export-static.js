// Exports the running site to static files for Azure Static Web Apps.
//
//   node tools/export-static.js [baseUrl] [outDir]
//   defaults: http://127.0.0.1:5080  out
//
// Reads /sitemap.xml for the page list, saves each page as <path>/index.html,
// then copies wwwroot, sitemap.xml, robots.txt, the 404 page and staticwebapp.config.json.
// Fails (exit 1) if any page doesn't return 200, so a broken page never deploys.

import { cp, mkdir, rm, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const base = (process.argv[2] ?? 'http://127.0.0.1:5080').replace(/\/$/, '');
const out = process.argv[3] ?? 'out';
const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const SITE_ORIGIN = 'https://sumtakehome.com';

async function fetchText(path, expectStatus = 200) {
  const res = await fetch(base + path);
  if (res.status !== expectStatus) throw new Error(`${path} returned ${res.status}, expected ${expectStatus}`);
  return res.text();
}

async function save(relPath, content) {
  const target = join(out, relPath);
  await mkdir(dirname(target), { recursive: true });
  await writeFile(target, content);
}

await rm(out, { recursive: true, force: true });
await mkdir(out, { recursive: true });

const sitemap = await fetchText('/sitemap.xml');
const paths = [...sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)].map((m) => new URL(m[1]).pathname);
if (!paths.length) throw new Error('sitemap.xml lists no pages');
if (!sitemap.includes(SITE_ORIGIN)) throw new Error(`sitemap.xml should use ${SITE_ORIGIN}`);

for (const path of paths) {
  const html = await fetchText(path);
  const file = path === '/' ? 'index.html' : join(path.slice(1), 'index.html');
  await save(file, html);
  console.log(`page  ${path}`);
}

await save('404.html', await fetchText('/not-found', 404));
await save('sitemap.xml', sitemap);
await save('robots.txt', await fetchText('/robots.txt'));

await cp(join(root, 'src/Pay.Web/wwwroot'), out, { recursive: true });
await cp(join(root, 'staticwebapp.config.json'), join(out, 'staticwebapp.config.json'));

console.log(`\nExported ${paths.length} pages to ${out}/`);
