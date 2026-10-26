// Page wiring for the paycheck calculator (browser only), on the national page and every state page (data-state on the
// calculator holds the state's code). The server renders the page with results already calculated
// (Pages/PaycheckPageModel.cs); this keeps them live with the same engine and wording, shows only the fields that apply, and
// mirrors the inputs into the URL so any result can be shared:
// ?type=w2&basis=salary&salary=60000&per=year&frequency=biweekly&status=single
import { computePaycheck } from './paycheck.js';
import * as text from './paycheck-text.js';

const TYPES = ['w2', '1099'];
const BASES = ['salary', 'hourly'];
const PERS = ['year', 'paycheck'];
const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];
const STATUSES = ['single', 'married', 'headOfHousehold'];
const AMOUNTS = ['salary', 'rate', 'hours', 'step3', 'step4a', 'step4b', 'step4c', 'k401', 'hsa', 'section125'];

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const stateCode = root.dataset.state || null;
  const state = stateCode ? data.states[stateCode] : null;
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const radio = (name, allowed) => {
    const checked = form.querySelector(`[name="${name}"]:checked`)?.value;
    return allowed.includes(checked) ? checked : allowed[0];
  };
  const setRadio = (name, value) => {
    form.querySelectorAll(`[name="${name}"]`).forEach((el) => { el.checked = el.value === value; });
  };

  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };

  /** The same input Pages/PaycheckPageModel.cs builds from the query string. */
  function readInput() {
    const type = radio('type', TYPES);
    const hourly = radio('basis', BASES) === 'hourly';
    const per = field('per').value === 'paycheck' ? 'paycheck' : 'year';
    const input = {
      type,
      pay: !hourly && per === 'paycheck' ? field('salary').value : 0,
      frequency: FREQUENCIES.includes(field('frequency').value) ? field('frequency').value : 'biweekly',
      status: STATUSES.includes(field('status').value) ? field('status').value : 'single',
      w4: {
        step2: field('step2').checked,
        step3: field('step3').value,
        step4a: field('step4a').value,
        step4b: field('step4b').value,
        step4c: field('step4c').value,
      },
      pretax: { k401: field('k401').value, hsa: field('hsa').value, section125: field('section125').value },
    };
    if (stateCode) input.state = stateCode;
    if (hourly) input.hourly = { rate: field('rate').value, hoursPerWeek: field('hours').value };
    else if (per === 'year') input.annualPay = field('salary').value;
    return { input, hourly };
  }

  /** Only the fields that apply: salary or hourly, and the W-4 panel for employees. */
  function showFields(type, hourly) {
    document.querySelectorAll('[data-basis]').forEach((el) => { el.hidden = el.dataset.basis !== (hourly ? 'hourly' : 'salary'); });
    document.querySelectorAll('[data-only]').forEach((el) => { el.hidden = el.dataset.only !== type; });
  }

  function syncUrl(type, hourly) {
    const params = new URLSearchParams({
      type, basis: hourly ? 'hourly' : 'salary', frequency: field('frequency').value, status: field('status').value,
    });
    if (hourly) {
      params.set('rate', field('rate').value);
      params.set('hours', field('hours').value);
    } else {
      params.set('salary', field('salary').value);
      params.set('per', field('per').value);
    }
    if (type === 'w2') {
      if (field('step2').checked) params.set('step2', '1');
      for (const name of AMOUNTS.slice(3)) if (field(name).value !== '') params.set(name, field(name).value);
    }
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  const row = (cells, header) => {
    const tr = document.createElement('tr');
    cells.forEach((cell, i) => tr.append(Object.assign(document.createElement(i === 0 && header ? 'th' : 'td'), { textContent: cell })));
    if (header) tr.firstChild.scope = 'row';
    return tr;
  };

  function render() {
    const { input, hourly } = readInput();
    const { type, frequency } = input;
    const r = computePaycheck(input, data);
    showFields(type, hourly);
    setOut('primaryLabel', text.primaryLabel(type));
    setOut('primary', text.primaryText(type, r));
    setOut('answer', text.answerText(type, frequency, r, state));
    setOut('shareOfPay', text.shareOfPayText(type, r, state));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(type, r, data, state).map(([label, value]) => {
      const div = document.createElement('div');
      div.append(Object.assign(document.createElement('dt'), { textContent: label }), Object.assign(document.createElement('dd'), { textContent: value }));
      return div;
    }));
    root.querySelector('[data-notes]').replaceChildren(
      ...text.notes(type, frequency, hourly, r, data, state).map((n) => Object.assign(document.createElement('li'), { textContent: n })));
    document.querySelector('[data-math]')?.replaceChildren(...text.mathRows(r, labels).map((cells) => row(cells, true)));
    syncUrl(type, hourly);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render.
  function applyUrl() {
    const params = new URLSearchParams(location.search);
    if (TYPES.includes(params.get('type'))) setRadio('type', params.get('type'));
    if (BASES.includes(params.get('basis'))) setRadio('basis', params.get('basis'));
    if (PERS.includes(params.get('per'))) field('per').value = params.get('per');
    if (FREQUENCIES.includes(params.get('frequency'))) field('frequency').value = params.get('frequency');
    if (STATUSES.includes(params.get('status'))) field('status').value = params.get('status');
    for (const name of AMOUNTS) if (params.has(name)) field(name).value = params.get(name);
    if (params.has('step2')) field('step2').checked = ['1', 'on', 'true'].includes(params.get('step2'));
    const adjusted = field('step2').checked || AMOUNTS.slice(3).some((name) => Number(field(name).value) > 0);
    if (adjusted) form.querySelector('details.adjustments').open = true;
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
  const root = document.querySelector('[data-calculator="paycheck"]');
  if (root) initPage(root);
}
