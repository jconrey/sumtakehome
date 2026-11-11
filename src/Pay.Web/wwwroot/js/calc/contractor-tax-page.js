// Page wiring for the 1099 tax calculator (browser only). The server renders the page with results already calculated
// (Pages/ContractorTax.cshtml.cs); this keeps them live with the same engine and wording and mirrors the inputs into the
// URL so any result can be shared: ?status=single&income=60000&expenses=5000
import { computeContractorTax, STATUSES } from './contractor-tax.js';
import * as text from './contractor-tax-text.js';
import { mathRows, money } from './paycheck-text.js';

const AMOUNTS = ['income', 'expenses'];

/** Rows of a <dl> from [label, value] pairs. */
const definitionRows = (pairs) => pairs.map(([label, value]) => {
  const div = document.createElement('div');
  div.append(Object.assign(document.createElement('dt'), { textContent: label }), Object.assign(document.createElement('dd'), { textContent: value }));
  return div;
});

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/ContractorTax.cshtml.cs builds from the query string. */
  function readInput() {
    return {
      status: STATUSES.includes(field('status').value) ? field('status').value : 'single',
      income: field('income').value,
      expenses: field('expenses').value,
    };
  }

  function render() {
    const input = readInput();
    const r = computeContractorTax(input, data);
    setOut('primary', money(r.totalTax));
    setOut('answer', text.answerText(r, data.taxYear));
    root.querySelector('[data-lines]').replaceChildren(...definitionRows(text.lines(r)));
    const schedule = text.schedule(r, data);
    root.querySelector('[data-schedule]').replaceChildren(...definitionRows(schedule));
    root.querySelector('[data-schedule-wrap]').hidden = schedule.length === 0;
    root.querySelector('[data-notes]').replaceChildren(
      ...text.notes(r, data).map((n) => Object.assign(document.createElement('li'), { textContent: n })));
    document.querySelector('[data-math]')?.replaceChildren(...mathRows(r, labels).map(([label, formula, value]) => {
      const tr = document.createElement('tr');
      tr.append(Object.assign(document.createElement('th'), { textContent: label, scope: 'row' }),
        Object.assign(document.createElement('td'), { textContent: formula }),
        Object.assign(document.createElement('td'), { textContent: value }));
      return tr;
    }));
    const params = new URLSearchParams({ status: r.status, income: field('income').value, expenses: field('expenses').value });
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (STATUSES.includes(q.get('status'))) field('status').value = q.get('status');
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
  const root = document.querySelector('[data-calculator="contractor-tax"]');
  if (root) initPage(root);
}
