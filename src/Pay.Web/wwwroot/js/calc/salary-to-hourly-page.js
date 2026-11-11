// Page wiring for the salary to hourly calculator (browser only). The server renders the page with results already
// calculated (Pages/SalaryToHourly.cshtml.cs); this keeps them live with the same engine and wording and mirrors the
// inputs into the URL so any result can be shared: ?amount=60000&per=year&hours=40&unpaid=2
import { computeSalaryToHourly } from './salary-to-hourly.js';
import * as text from './salary-to-hourly-text.js';
import { mathRows } from './paycheck-text.js';

const FIELDS = ['amount', 'per', 'hours', 'unpaid'];

/** The paycheck calculator with this yearly pay filled in (mirror of SalaryToHourlyModel.PaycheckLink). */
const paycheckLink = (yearlyPay) =>
  `/?type=w2&basis=salary&salary=${Number(yearlyPay.toFixed(2))}&per=year&frequency=biweekly`;

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/SalaryToHourly.cshtml.cs builds from the query string. */
  const readInput = () => ({
    amount: field('amount').value,
    per: field('per').value,
    hoursPerWeek: field('hours').value,
    unpaidWeeks: field('unpaid').value,
  });

  function render() {
    const r = computeSalaryToHourly(readInput(), data);
    const [label, value] = text.primary(r);
    setOut('primaryLabel', label);
    setOut('primary', value);
    setOut('answer', text.answerText(r));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r).map(([l, v]) => {
      const div = document.createElement('div');
      div.append(Object.assign(document.createElement('dt'), { textContent: l }), Object.assign(document.createElement('dd'), { textContent: v }));
      return div;
    }));
    root.querySelector('[data-notes]').replaceChildren(
      ...text.notes(r, data).map((n) => Object.assign(document.createElement('li'), { textContent: n })));
    root.querySelector('[data-paycheck-link]')?.setAttribute('href', paycheckLink(r.yearlyPay));
    document.querySelector('[data-math]')?.replaceChildren(...mathRows(r, labels).map(([l, formula, v]) => {
      const tr = document.createElement('tr');
      tr.append(Object.assign(document.createElement('th'), { textContent: l, scope: 'row' }),
        Object.assign(document.createElement('td'), { textContent: formula }),
        Object.assign(document.createElement('td'), { textContent: v }));
      return tr;
    }));
    const params = new URLSearchParams();
    for (const name of FIELDS) if (field(name).value !== '') params.set(name, field(name).value);
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render. A shared link names every field it uses, so the rest start blank (the
  // period falls back to a year, like the server).
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (![...q.keys()].some((k) => FIELDS.includes(k))) return;
    for (const name of FIELDS) {
      if (name === 'per') {
        const per = q.get('per');
        field('per').value = [...field('per').options].some((o) => o.value === per) ? per : 'year';
      } else {
        field(name).value = q.get(name) ?? '';
      }
    }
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
  const root = document.querySelector('[data-calculator="salary-to-hourly"]');
  if (root) initPage(root);
}
