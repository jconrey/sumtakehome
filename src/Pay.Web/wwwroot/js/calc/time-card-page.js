// Page wiring for the time card calculator (browser only). The server renders the page with results already
// calculated (Pages/TimeCard.cshtml.cs); this keeps them live with the same engine and wording and mirrors the inputs
// into the URL so any result can be shared: ?rate=20&round=15&i2=09:00&o2=17:30&b2=30 ...
import { computeTimeCard } from './time-card.js';
import * as text from './time-card-text.js';
import { mathRows } from './paycheck-text.js';
import { hours } from './overtime-text.js';

const MAX_DAYS = 14;
const DAY_FIELDS = Array.from({ length: MAX_DAYS }, (_, i) => [`i${i + 1}`, `o${i + 1}`, `b${i + 1}`]);
/** Every query-string field, the same list as TimeCardModel.FieldNames. */
const FIELDS = ['rate', 'round', 'weeks', ...DAY_FIELDS.flat()];
/** What a select shows when a shared link doesn't name it. */
const SELECT_DEFAULTS = { round: '0', weeks: '1' };

function initPage(root) {
  const data = JSON.parse(document.getElementById('tax-data').textContent);
  const labels = JSON.parse(document.getElementById('trace-labels').textContent);
  const perWeek = data.timeCard.workweek.days;
  const form = root.querySelector('form');
  const field = (name) => form.elements.namedItem(name);
  const setOut = (key, value) => {
    root.querySelectorAll(`[data-out="${key}"]`).forEach((el) => { el.textContent = value; });
  };
  const cell = (tag, value, attrs = {}) => Object.assign(document.createElement(tag), { textContent: value, ...attrs });

  /** The same input Pages/TimeCard.cshtml.cs builds from the query string. */
  const readInput = () => ({
    rate: field('rate').value,
    round: field('round').value,
    weeks: field('weeks').value,
    days: DAY_FIELDS.map(([i, o, b]) => ({ in: field(i).value, out: field(o).value, break: field(b).value })),
  });

  function render() {
    const input = readInput();
    const r = computeTimeCard(input, data);
    const rate = Number(input.rate) > 0 ? Number(input.rate) : 0;

    root.querySelectorAll('[data-week]').forEach((fs) => {
      const week = Number(fs.dataset.week);
      fs.hidden = week > r.weeks;
      if (week === 1) fs.querySelector('legend').textContent = r.weeks === 2 ? 'Week 1' : 'Your workweek';
    });
    root.querySelectorAll('[data-day-total]').forEach((out) => {
      const d = r.days[Number(out.dataset.dayTotal)];
      out.textContent = d ? text.dayTotal(d) : '';
    });

    setOut('primary', text.clock(r.totalMinutes));
    setOut('decimal', hours(r.hoursWorked));
    setOut('answer', text.answerText(r, rate));
    root.querySelector('[data-lines]').replaceChildren(...text.lines(r, rate, data).map(([label, value]) => {
      const div = document.createElement('div');
      div.append(cell('dt', label), cell('dd', value));
      return div;
    }));
    const rows = text.dayRows(r);
    root.querySelector('[data-days-wrap]').hidden = rows.length === 0;
    root.querySelector('[data-days]').replaceChildren(...rows.map(([day, times, clock, dec]) => {
      const tr = document.createElement('tr');
      tr.append(cell('th', day, { scope: 'row' }), cell('td', times), cell('td', clock), cell('td', dec));
      return tr;
    }));
    root.querySelector('[data-notes]').replaceChildren(...text.notes(r, data).map((n) => cell('li', n)));
    document.querySelector('[data-math]')?.replaceChildren(...mathRows(r, labels).map(([label, formula, value]) => {
      const tr = document.createElement('tr');
      tr.append(cell('th', label, { scope: 'row' }), cell('td', formula), cell('td', value));
      return tr;
    }));

    // Only the fields in use go in the link: no week 2 on a one-week card, no defaults for the selects.
    const params = new URLSearchParams();
    for (const name of FIELDS) {
      const value = field(name).value;
      if (value === '' || SELECT_DEFAULTS[name] === value) continue;
      const day = /^[iob](\d+)$/.exec(name);
      if (day && Number(day[1]) > r.weeks * perWeek) continue;
      params.set(name, value);
    }
    history.replaceState(null, '', `${location.pathname}?${params}`);
  }

  // The static site serves the same pre-rendered HTML for every link, so a shared link's inputs must be applied from
  // the query string before the first render. A shared link names every field it uses, so the rest start blank.
  function applyUrl() {
    const q = new URLSearchParams(location.search);
    if (![...q.keys()].some((k) => FIELDS.includes(k))) return;
    for (const name of FIELDS) field(name).value = q.get(name) ?? SELECT_DEFAULTS[name] ?? '';
  }

  form.addEventListener('input', render);
  form.addEventListener('change', render);
  form.addEventListener('submit', (e) => e.preventDefault());

  const presets = root.querySelector('[data-presets]');
  if (presets) {
    presets.hidden = false;
    // Monday is the second day of the workweek as the form lays it out (Sun to Sat).
    presets.querySelector('[data-copy-first]')?.addEventListener('click', () => {
      const [mi, mo, mb] = DAY_FIELDS[1];
      for (let d = 2; d <= 5; d++) {
        const [i, o, b] = DAY_FIELDS[d];
        field(i).value = field(mi).value;
        field(o).value = field(mo).value;
        field(b).value = field(mb).value;
      }
      render();
    });
    presets.querySelector('[data-clear]')?.addEventListener('click', () => {
      for (const name of DAY_FIELDS.flat()) field(name).value = '';
      render();
    });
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
  const root = document.querySelector('[data-calculator="time-card"]');
  if (root) initPage(root);
}
