// Page wiring for the no-tax-on-overtime calculator (browser only). The server renders the page with results already
// calculated (Pages/OvertimeDeduction.cshtml.cs); this keeps them live with the same engine and wording, shows only the
// fields that apply, and mirrors the inputs into the URL so any result can be shared:
// ?year=2026&status=single&basis=hours&rate=25&hours=5&weeks=52&magi=70000
import { computeOvertimeDeduction, STATUSES } from './overtime-deduction.js';
import * as text from './overtime-deduction-text.js';
import { mathRows, money } from './paycheck-text.js';

const BASES = ['hours', 'known'];
const AMOUNTS = ['rate', 'hours', 'weeks', 'known', 'magi'];

function initPage(root) {
  const data = JSON.parse(document.getElementById('overtime-deduction-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const years = Object.keys(data.years);
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const basis = () => form.querySelector('[name="basis"]:checked')?.value === 'known' ? 'known' : 'hours';
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/OvertimeDeduction.cshtml.cs builds from the query string. */
  function readInput() {
    const known = basis() === 'known';
    return {
      year: Number(years.includes(field('year').value) ? field('year').value : years.at(-1)),
      status: STATUSES.includes(field('status').value) ? field('status').value : 'single',
      known: known ? field('known').value : null,
      rate: field('rate').value,
      hours: field('hours').value,
      weeks: field('weeks').value,
      magi: field('magi').value,
    };
  }

  function render() {
    const input = readInput();
    const r = computeOvertimeDeduction(input, data);
    document.querySelectorAll('[data-basis]').forEach((el) => { el.hidden = el.dataset.basis !== basis(); });
    setOut('primary', money(r.taxSaved));
    setOut('answer', text.answerText(r));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r, data.years[r.year]).map(([label, value]) => {
      const div = document.createElement('div');
      div.append(Object.assign(document.createElement('dt'), { textContent: label }), Object.assign(document.createElement('dd'), { textContent: value }));
      return div;
    }));
    root.querySelector('[data-notes]').replaceChildren(
      ...text.notes(r).map((n) => Object.assign(document.createElement('li'), { textContent: n })));
    document.querySelector('[data-math]')?.replaceChildren(...mathRows(r, labels).map(([label, formula, value]) => {
      const tr = document.createElement('tr');
      tr.append(Object.assign(document.createElement('th'), { textContent: label, scope: 'row' }),
        Object.assign(document.createElement('td'), { textContent: formula }),
        Object.assign(document.createElement('td'), { textContent: value }));
      return tr;
    }));
    const params = new URLSearchParams({ year: String(r.year), status: r.status, basis: basis() });
    for (const name of basis() === 'known' ? ['known', 'magi'] : ['rate', 'hours', 'weeks', 'magi']) params.set(name, field(name).value);
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (years.includes(q.get('year'))) field('year').value = q.get('year');
    if (STATUSES.includes(q.get('status'))) field('status').value = q.get('status');
    if (BASES.includes(q.get('basis'))) form.querySelectorAll('[name="basis"]').forEach((el) => { el.checked = el.value === q.get('basis'); });
    for (const name of AMOUNTS) if (q.has(name)) field(name).value = q.get(name);
  }

  form.addEventListener('input', render);
  form.addEventListener('change', render);
  form.addEventListener('submit', (e) => e.preventDefault());

  const copy = root.querySelector('[data-copy-link]');
  copy?.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(location.href);
      copy.textContent = 'Link copied';
    } catch {
      copy.textContent = 'Copy the link in the address bar to share';
    }
    setTimeout(() => { copy.textContent = 'Copy link to these numbers'; }, 2500);
  });

  applyUrl();
  render();
}

if (typeof document !== 'undefined') {
  const root = document.querySelector('[data-calculator="overtime-deduction"]');
  if (root) initPage(root);
}
