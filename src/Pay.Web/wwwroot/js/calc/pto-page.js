// Page wiring for the PTO calculator (browser only). The server renders the page with results already calculated
// (Pages/Pto.cshtml.cs); this keeps them live with the same engine and wording and mirrors the inputs into the URL so
// any result can be shared: ?method=year&amount=15&unit=days&day=8&frequency=biweekly&paychecks=26
import { computePto } from './pto.js';
import * as text from './pto-text.js';
import { hours } from './overtime-text.js';
import { mathRows } from './paycheck-text.js';

const METHODS = ['year', 'hours'];
const FIELDS_BY_METHOD = { year: ['amount', 'unit', 'day'], hours: ['earn', 'per', 'week', 'day'] };
const OPTIONAL = ['balance', 'paychecks', 'cap', 'rate'];
const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const method = () => (form.querySelector('[name="method"]:checked')?.value === 'hours' ? 'hours' : 'year');
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/Pto.cshtml.cs builds from the query string. */
  const readInput = () => ({
    method: method(),
    amount: field('amount').value,
    unit: field('unit').value,
    hoursPerDay: field('day').value,
    earn: field('earn').value,
    per: field('per').value,
    hoursPerWeek: field('week').value,
    frequency: field('frequency').value,
    balance: field('balance').value,
    cap: field('cap').value,
    paychecks: field('paychecks').value,
    rate: field('rate').value,
  });

  function render() {
    const input = readInput();
    const r = computePto(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    document.querySelectorAll('[data-basis]').forEach((el) => { el.hidden = el.dataset.basis !== input.method; });
    setOut('primary', hours(r.perPaycheck));
    setOut('answer', text.answerText(r));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r, rate, input.frequency).map(([label, value]) => {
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
    const params = new URLSearchParams({ method: input.method });
    for (const name of FIELDS_BY_METHOD[input.method]) params.set(name, field(name).value);
    params.set('frequency', input.frequency);
    for (const name of OPTIONAL) if (field(name).value !== '') params.set(name, field(name).value);
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render. A shared link names every field its method uses, so those and the
  // optional fields start blank when missing; the other method's fields keep their defaults.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (!METHODS.includes(q.get('method'))) return;
    form.querySelectorAll('[name="method"]').forEach((el) => { el.checked = el.value === q.get('method'); });
    for (const name of [...FIELDS_BY_METHOD[q.get('method')], ...OPTIONAL]) {
      if (name === 'unit') field(name).value = q.get(name) === 'hours' ? 'hours' : 'days';
      else field(name).value = q.get(name) ?? '';
    }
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
  const root = document.querySelector('[data-calculator="pto"]');
  if (root) initPage(root);
}
