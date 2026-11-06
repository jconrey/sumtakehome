// Page wiring for the overtime calculator (browser only). The server renders the page with results already calculated
// (Pages/Overtime.cshtml.cs); this keeps them live with the same engine and wording and mirrors the inputs into the URL
// so any result can be shared: ?rate=25&hours=45&multiplier=1.5&frequency=biweekly
import { computeOvertime } from './overtime.js';
import * as text from './overtime-text.js';
import { mathRows, money } from './paycheck-text.js';

const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];
const MULTIPLES = ['1.5', '2'];

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/Overtime.cshtml.cs builds from the query string. */
  function readInput() {
    return {
      rate: field('rate').value,
      hours: field('hours').value,
      multiplier: MULTIPLES.includes(field('multiplier').value) ? field('multiplier').value : MULTIPLES[0],
      frequency: FREQUENCIES.includes(field('frequency').value) ? field('frequency').value : 'biweekly',
    };
  }

  const params = (input) => new URLSearchParams({
    rate: input.rate, hours: input.hours, multiplier: input.multiplier, frequency: input.frequency,
  });

  function render() {
    const input = readInput();
    const r = computeOvertime(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    setOut('primary', money(r.weeklyPay));
    setOut('answer', text.answerText(r, rate, data));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r, rate, input.frequency, data).map(([label, value]) => {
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
    const takeHome = root.querySelector('[data-take-home]');
    if (takeHome) {
      takeHome.href = `/?${new URLSearchParams({ type: 'w2', basis: 'hourly', rate: input.rate, hours: input.hours, frequency: input.frequency })}`;
    }
    history.replaceState(null, '', `${location.pathname}?${params(input)}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    for (const name of ['rate', 'hours']) if (q.has(name)) field(name).value = q.get(name);
    if (MULTIPLES.includes(q.get('multiplier'))) field('multiplier').value = q.get('multiplier');
    if (FREQUENCIES.includes(q.get('frequency'))) field('frequency').value = q.get('frequency');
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
  const root = document.querySelector('[data-calculator="overtime"]');
  if (root) initPage(root);
}
