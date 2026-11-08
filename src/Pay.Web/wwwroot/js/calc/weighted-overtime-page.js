// Page wiring for the weighted overtime calculator (browser only). The server renders the page with results already
// calculated (Pages/WeightedOvertime.cshtml.cs); this keeps them live with the same engine and wording and mirrors the
// inputs into the URL so any result can be shared: ?rate1=20&hours1=30&rate2=25&hours2=15&bonus=50
import { computeWeightedOvertime } from './weighted-overtime.js';
import * as text from './weighted-overtime-text.js';
import { mathRows, money } from './paycheck-text.js';

const ROWS = 3;
const FIELDS = [...Array.from({ length: ROWS }, (_, i) => [`rate${i + 1}`, `hours${i + 1}`]).flat(), 'bonus'];

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/WeightedOvertime.cshtml.cs builds from the query string. */
  function readInput() {
    return {
      rows: Array.from({ length: ROWS }, (_, i) => ({ rate: field(`rate${i + 1}`).value, hours: field(`hours${i + 1}`).value })),
      otherPay: field('bonus').value,
    };
  }

  function render() {
    const r = computeWeightedOvertime(readInput(), data);
    setOut('primary', money(r.weeklyPay));
    setOut('answer', text.answerText(r, data));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r, data).map(([label, value]) => {
      const div = document.createElement('div');
      div.append(Object.assign(document.createElement('dt'), { textContent: label }), Object.assign(document.createElement('dd'), { textContent: value }));
      return div;
    }));
    root.querySelector('[data-notes]').replaceChildren(
      ...text.notes(r, data).map((n) => Object.assign(document.createElement('li'), { textContent: n })));
    document.querySelector('[data-math]')?.replaceChildren(...mathRows(r, labels).map(([label, formula, value]) => {
      const tr = document.createElement('tr');
      tr.append(Object.assign(document.createElement('th'), { textContent: label, scope: 'row' }),
        Object.assign(document.createElement('td'), { textContent: formula }),
        Object.assign(document.createElement('td'), { textContent: value }));
      return tr;
    }));
    const params = new URLSearchParams();
    for (const name of FIELDS) if (field(name).value !== '') params.set(name, field(name).value);
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render. A shared link names every field it uses, so the rest start blank.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (![...q.keys()].some((k) => FIELDS.includes(k))) return;
    for (const name of FIELDS) field(name).value = q.get(name) ?? '';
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
  const root = document.querySelector('[data-calculator="weighted-overtime"]');
  if (root) initPage(root);
}
