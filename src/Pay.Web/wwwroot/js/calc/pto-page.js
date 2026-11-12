// Page wiring for the PTO calculator and its time-off planner (browser only). The server renders the page with results
// already calculated (Pages/Pto.cshtml.cs); this keeps them live with the same engines and wording and mirrors the
// inputs into the URL so any result can be shared:
// ?method=year&amount=15&unit=days&day=8&frequency=biweekly&paychecks=26&preset=federal&carry=40
// The planner's inputs sit outside the form element but join it with form="pto-form", so their events bubble to the
// planner section rather than the form.
import { computePto } from './pto.js';
import * as text from './pto-text.js';
import { planTimeOff } from './pto-planner.js';
import * as planText from './pto-planner-text.js';
import { hours } from './overtime-text.js';
import { mathRows } from './paycheck-text.js';

const METHODS = ['year', 'hours'];
const FIELDS_BY_METHOD = { year: ['amount', 'unit', 'day'], hours: ['earn', 'per', 'week', 'day'] };
const OPTIONAL = ['balance', 'paychecks', 'cap', 'rate'];
const PLAN_OPTIONAL = ['payday', 'carry', 'keep'];
const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];

const el = (tag, props = {}, ...children) => {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children);
  return node;
};

/** The visitor's today as yyyy-mm-dd, in their own time zone. */
function today() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const form = root.querySelector('form');
  const planner = document.querySelector('[data-planner]');
  const field = (name) => form.elements.namedItem(name);
  const method = () => (form.querySelector('[name="method"]:checked')?.value === 'hours' ? 'hours' : 'year');
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((node) => { node.textContent = value; });
  };
  const holidayBoxes = () => [...planner.querySelectorAll('input[type="checkbox"][name="h"]')];
  const moveBox = () => planner.querySelector('input[type="checkbox"][name="wk"]');
  const customInputs = () => [...planner.querySelectorAll('input[name="add"]')];
  const presetSelect = () => planner.querySelector('[data-preset]');
  const presetKeys = () => (presetSelect().selectedOptions[0]?.dataset.holidays || '').split(',').filter(Boolean);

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

  const readPlan = (input, r) => ({
    start: today(),
    holidays: holidayBoxes().filter((b) => b.checked).map((b) => b.value),
    custom: customInputs().map((i) => i.value).filter(Boolean),
    weekend: moveBox().checked ? 'move' : 'none',
    perPaycheck: r.perPaycheck,
    frequency: input.frequency,
    nextPayday: field('payday').value,
    balance: input.balance,
    cap: input.cap,
    hoursPerDay: input.hoursPerDay,
    carryover: field('carry').value,
    reserve: field('keep').value,
  });

  const breakItem = (row, withBalance) => el('li', {},
    el('p', { className: 'break-when', textContent: row[0] }),
    el('p', { className: 'break-meta' }, el('strong', { textContent: row[1] }), ` for ${row[2]}`),
    el('p', { className: 'break-around', textContent: withBalance ? `Around ${row[3]} · ${row[4]} left after` : `Around ${row[3]}` }));

  const mathRow = ([label, formula, value]) => el('tr', {},
    el('th', { textContent: label, scope: 'row' }), el('td', { textContent: formula }), el('td', { textContent: value }));

  /** The same months and cells as the server's calendar. */
  function calendar(plan) {
    const kinds = new Map(plan.days.map((d) => [d.date, d]));
    const [sy, sm] = plan.start.split('-').map(Number);
    const [ey, em] = plan.end.split('-').map(Number);
    const tables = [];
    for (let y = sy, m = sm; y < ey || (y === ey && m <= em); m === 12 ? (y++, m = 1) : m++) {
      const lead = new Date(Date.UTC(y, m - 1, 1)).getUTCDay();
      const count = new Date(Date.UTC(y, m, 0)).getUTCDate();
      const head = el('tr', {}, ...['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']
        .map((name) => el('th', { scope: 'col', abbr: name, textContent: name[0] })));
      const rows = [];
      for (let w = 0; w < Math.floor((lead + count + 6) / 7); w++) {
        const tr = el('tr');
        for (let c = 0; c < 7; c++) {
          const n = w * 7 + c - lead + 1;
          if (n < 1 || n > count) { tr.append(el('td')); continue; }
          const date = `${y}-${String(m).padStart(2, '0')}-${String(n).padStart(2, '0')}`;
          const day = kinds.get(date);
          if (!day) { tr.append(el('td', { className: 'cal-out', textContent: String(n) })); continue; }
          tr.append(el('td', { className: planText.cellClass(day.kind, day.payday) }, String(n),
            el('span', { className: 'visually-hidden', textContent: planText.cellLabel(day.kind, day.payday) })));
        }
        rows.push(tr);
      }
      tables.push(el('table', { className: 'cal-month' },
        el('caption', { textContent: planText.monthTitle(y, m) }), el('thead', {}, head), el('tbody', {}, ...rows)));
    }
    return tables;
  }

  function renderPlan(input, r) {
    const plan = planTimeOff(readPlan(input, r), data.holidays);
    const hpd = Number(input.hoursPerDay) > 0 ? Number(input.hoursPerDay) : 0;
    planner.querySelector('[data-payday-field]').hidden = !['weekly', 'biweekly'].includes(input.frequency);
    planner.querySelector('[data-plan-answer]').textContent = planText.answer(plan, hpd);
    planner.querySelector('[data-plan-notes]').replaceChildren(...planText.notes(plan, hpd).map((n) => el('li', { textContent: n })));
    planner.querySelector('[data-plan-asof]').textContent = planText.asOf(plan);
    planner.querySelector('[data-breaks]').replaceChildren(...planText.breakRows(plan).map((row) => breakItem(row, true)));
    planner.querySelector('[data-ideas]').replaceChildren(...planText.ideaRows(plan).map((row) => breakItem(row, false)));
    planner.querySelector('[data-holidays]').replaceChildren(...planText.holidayRows(plan).map(([date, name]) =>
      el('tr', {}, el('th', { scope: 'row', textContent: date }), el('td', { textContent: name }))));
    planner.querySelector('[data-plan-math]').replaceChildren(...mathRows(plan, labels).map(mathRow));
    planner.querySelector('[data-calendar]').replaceChildren(...calendar(plan));
  }

  function render() {
    const input = readInput();
    const r = computePto(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;
    document.querySelectorAll('[data-basis]').forEach((node) => { node.hidden = node.dataset.basis !== input.method; });
    setOut('primary', hours(r.perPaycheck));
    setOut('answer', text.answerText(r));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r, rate, input.frequency).map(([label, value]) =>
      el('div', {}, el('dt', { textContent: label }), el('dd', { textContent: value }))));
    root.querySelector('[data-notes]').replaceChildren(...text.notes(r, data).map((n) => el('li', { textContent: n })));
    document.querySelector('[data-math]')?.replaceChildren(...mathRows(r, labels).map(mathRow));
    if (planner) renderPlan(input, r);

    const params = new URLSearchParams({ method: input.method });
    for (const name of FIELDS_BY_METHOD[input.method]) params.set(name, field(name).value);
    params.set('frequency', input.frequency);
    for (const name of OPTIONAL) if (field(name).value !== '') params.set(name, field(name).value);
    if (planner) {
      params.set('preset', presetSelect().value);
      const ticked = holidayBoxes().filter((b) => b.checked).map((b) => b.value);
      const preset = presetKeys();
      if (ticked.length !== preset.length || ticked.some((k) => !preset.includes(k))) params.set('h', ticked.join(','));
      if (!moveBox().checked) params.set('wk', 'none');
      for (const name of PLAN_OPTIONAL) if (field(name).value !== '') params.set(name, field(name).value);
      for (const input of customInputs()) if (input.value) params.append('add', input.value);
    }
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render. A shared link names every field its method uses, so those and the
  // optional fields start blank when missing; the other method's fields keep their defaults.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (METHODS.includes(q.get('method'))) {
      form.querySelectorAll('[name="method"]').forEach((node) => { node.checked = node.value === q.get('method'); });
      for (const name of [...FIELDS_BY_METHOD[q.get('method')], ...OPTIONAL]) {
        if (name === 'unit') field(name).value = q.get(name) === 'hours' ? 'hours' : 'days';
        else field(name).value = q.get(name) ?? '';
      }
      if (FREQUENCIES.includes(q.get('frequency'))) field('frequency').value = q.get('frequency');
    }
    if (!planner || !q.has('preset')) return;
    const select = presetSelect();
    if ([...select.options].some((o) => o.value === q.get('preset'))) select.value = q.get('preset');
    const keys = q.has('h') ? q.getAll('h').flatMap((v) => v.split(',')) : presetKeys();
    holidayBoxes().forEach((b) => { b.checked = keys.includes(b.value); });
    moveBox().checked = q.get('wk') !== 'none';
    for (const name of PLAN_OPTIONAL) field(name).value = q.get(name) ?? '';
    const added = q.getAll('add');
    customInputs().forEach((input, i) => { input.value = added[i] ?? ''; });
  }

  form.addEventListener('input', render);
  form.addEventListener('change', render);
  form.addEventListener('submit', (e) => e.preventDefault());
  if (planner) {
    // Picking a schedule ticks its holidays; editing the ticks afterwards keeps the schedule's name as the starting point.
    presetSelect().addEventListener('change', () => {
      const keys = presetKeys();
      holidayBoxes().forEach((b) => { b.checked = keys.includes(b.value); });
    });
    planner.addEventListener('input', render);
    planner.addEventListener('change', render);
  }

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
