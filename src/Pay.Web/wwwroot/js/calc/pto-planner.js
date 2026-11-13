// The PTO calculator's time-off planner in JavaScript (planTimeOff): over the 365 days from the start date, the breaks
// that string PTO days between weekends and holidays, ranked by days off per PTO day, and the set the balance can pay
// for as PTO accrues each payday (stopping at the cap) and is cut to the carryover limit after December 31. Mirror of
// src/Pay.Core/TimeOffPlanner.cs; both are checked against data/test-vectors/pto-planner.json. The holiday rules come
// from the year's data (holidays, from holidays.json), inlined in the page by the server.
//
// Dates are whole days since 1970-01-01 (UTC), so daylight saving time never moves one; ISO strings in and out.

export const HORIZON_DAYS = 365;
const MAX_BREAK_DAYS = 16;
const MAX_PTO_DAYS = 9;
const MAX_IDEAS = 8;
const EPSILON = 1e-9;
const MS_PER_DAY = 86400000;
const WEEKDAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const FREQUENCIES = ['weekly', 'biweekly', 'semimonthly', 'monthly'];
export const CUSTOM_NAME = 'Your day off';

export const dayNumber = (y, m, d) => Date.UTC(y, m - 1, d) / MS_PER_DAY;
/** 0 Sunday … 6 Saturday. */
export const weekday = (n) => (((n + 4) % 7) + 7) % 7;
const parts = (n) => {
  const d = new Date(n * MS_PER_DAY);
  return { y: d.getUTCFullYear(), m: d.getUTCMonth() + 1, d: d.getUTCDate() };
};
export const iso = (n) => new Date(n * MS_PER_DAY).toISOString().slice(0, 10);
const daysInMonth = (y, m) => new Date(Date.UTC(y, m, 0)).getUTCDate();

/** "2026-11-20" → its day number; blank or anything else → null (mirror of TimeOffPlanner.ParseDate). */
export function parseDate(s) {
  if (typeof s !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(s)) return null;
  const [y, m, d] = s.split('-').map(Number);
  if (m < 1 || m > 12 || d < 1 || d > daysInMonth(y, m)) return null;
  return dayNumber(y, m, d);
}

function nonNegative(v) {
  const n = typeof v === 'string' && v.trim() === '' ? 0 : Number(v);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

/** Carryover: blank or not a number means no limit (null); negative counts as zero. */
function limit(v) {
  if (v === null || v === undefined || String(v).trim() === '') return null;
  const n = Number(v);
  if (!Number.isFinite(n)) return null;
  return n > 0 ? n : 0;
}

const allRules = (rules) => [...rules.federal.list, ...rules.employer.list];

/** The nth weekday (0 Sunday) of a month; n -1 is the last. */
export function nthWeekday(y, m, wd, n) {
  if (n < 0) {
    const last = dayNumber(y, m, daysInMonth(y, m));
    return last - ((weekday(last) - wd + 7) % 7);
  }
  const first = dayNumber(y, m, 1);
  return first + ((wd - weekday(first) + 7) % 7) + 7 * (n - 1);
}

/** Gregorian Easter Sunday (the anonymous Gregorian algorithm, Meeus/Jones/Butcher). */
export function easter(year) {
  const a = year % 19, b = Math.floor(year / 100), c = year % 100, d = Math.floor(b / 4), e = b % 4;
  const f = Math.floor((b + 8) / 25), g = Math.floor((b - f + 1) / 3);
  const h = (19 * a + b - d - g + 15) % 30, i = Math.floor(c / 4), k = c % 4;
  const l = (32 + 2 * e + 2 * i - h - k) % 7, m = Math.floor((a + 11 * h + 22 * l) / 451);
  const x = h + l - 7 * m + 114;
  return dayNumber(year, Math.floor(x / 31), (x % 31) + 1);
}

/** The rule's actual date in a year, before any weekend move. */
export function holidayDate(rules, rule, year) {
  const find = (key) => {
    const r = allRules(rules).find((x) => x.key === key);
    if (!r) throw new Error(`No holiday "${key}"`);
    return r;
  };
  switch (rule.rule) {
    case 'fixed': return dayNumber(year, rule.month, rule.day);
    case 'nthWeekday': return nthWeekday(year, rule.month, WEEKDAYS.indexOf(rule.weekday), rule.n);
    case 'before': return holidayDate(rules, find(rule.of), year) - 1;
    case 'after': return holidayDate(rules, find(rule.of), year) + 1;
    case 'goodFriday': return easter(year) - 2;
    default: throw new Error(`Unknown holiday rule "${rule.rule}" for ${rule.key}`);
  }
}

/** Saturday moves to Friday and Sunday to Monday (OPM). */
export function observed(n) {
  const wd = weekday(n);
  return wd === 6 ? n - 1 : wd === 0 ? n + 1 : n;
}

/** Map of day number → names: the chosen holidays in years from..to (moved off weekends when move) and custom dates. */
export function holidayDates(rules, keys, custom, move, from, to) {
  const names = new Map();
  const add = (n, name) => {
    if (!names.has(n)) names.set(n, []);
    if (!names.get(n).includes(name)) names.get(n).push(name);
  };
  for (const rule of allRules(rules).filter((r) => keys.includes(r.key))) {
    for (let y = from; y <= to; y++) {
      const n = holidayDate(rules, rule, y);
      add(move ? observed(n) : n, rule.name);
    }
  }
  for (const n of custom) add(n, CUSTOM_NAME);
  return names;
}

/** Paydays from start to end (mirror of TimeOffPlanner.Paydays). */
export function paydays(start, end, frequency, next) {
  const list = [];
  if (frequency === 'semimonthly' || frequency === 'monthly') {
    let { y, m } = parts(start);
    while (dayNumber(y, m, 1) <= end) {
      const last = dayNumber(y, m, daysInMonth(y, m));
      const dates = frequency === 'semimonthly' ? [dayNumber(y, m, 15), last] : [last];
      for (const d of dates) if (d >= start && d <= end) list.push(d);
      if (m === 12) { y += 1; m = 1; } else m += 1;
    }
    return list;
  }
  const step = frequency === 'biweekly' ? 14 : 7;
  const p = next ?? start + ((5 - weekday(start) + 7) % 7);
  const offset = (((p - start) % step) + step) % step;
  for (let d = start + offset; d <= end; d += step) list.push(d);
  return list;
}

const byRank = (a, b) => (b.days * a.pto - a.days * b.pto) || (b.days - a.days) || (a.start - b.start);
const overlaps = (a, b) => a.start <= b.end && b.start <= a.end;

function runLedger(start, end, pto, pays, o) {
  let bal = o.balance, accrued = 0, lost = 0, used = 0, forfeited = 0;
  const after = new Map();
  let affordable = true;
  for (let d = start; d <= end; d++) {
    if (pays.has(d)) {
      const add = o.cap === 0 ? o.per : Math.max(0, Math.min(o.per, o.cap - bal));
      bal += add;
      accrued += add;
      lost += o.per - add;
    }
    if (pto.has(d)) {
      bal -= o.hpd;
      used += o.hpd;
      after.set(d, bal);
      if (bal < o.reserve - EPSILON) affordable = false;
    }
    if (o.carry !== null && bal > o.carry) {
      const { m, d: day } = parts(d);
      if (m === 12 && day === 31) {
        forfeited += bal - o.carry;
        bal = o.carry;
      }
    }
  }
  return { affordable, accrued, lost, used, forfeited, end: bal, after };
}

/**
 * input: { start, holidays: [keys], custom: [ISO dates], weekend, perPaycheck, frequency, nextPayday, balance, cap,
 * hoursPerDay, carryover, reserve } as typed. weekend 'none' leaves weekend holidays where they fall; an unknown
 * frequency counts as weekly; a blank carryover is no limit. rules is the data's holidays section.
 */
export function planTimeOff(input, rules) {
  const start = parseDate(input.start);
  const end = start + HORIZON_DAYS - 1;
  const o = {
    per: nonNegative(input.perPaycheck),
    hpd: nonNegative(input.hoursPerDay),
    balance: nonNegative(input.balance),
    cap: nonNegative(input.cap),
    carry: limit(input.carryover),
    reserve: nonNegative(input.reserve),
  };
  const frequency = FREQUENCIES.includes(input.frequency) ? input.frequency : 'weekly';
  const custom = (input.custom ?? []).map(parseDate).filter((n) => n !== null);
  const names = holidayDates(rules, input.holidays ?? [], custom, input.weekend !== 'none', parts(start).y - 1, parts(end).y + 1);
  const kind = (d) => {
    const wd = weekday(d);
    if (wd === 0 || wd === 6) return 'weekend';
    return names.has(d) ? 'holiday' : 'work';
  };
  const name = (d) => names.get(d).join(' and ');

  const holidays = [...names.keys()].filter((d) => d >= start && d <= end).sort((a, b) => a - b)
    .map((d) => ({ date: iso(d), name: name(d) }));
  const payList = paydays(start, end, frequency, parseDate(input.nextPayday));
  const pays = new Set(payList);

  const candidates = [];
  if (o.hpd > 0) {
    for (let s = start; s <= end; s++) {
      if (kind(s - 1) !== 'work') continue;
      for (let length = 1; length <= MAX_BREAK_DAYS; length++) {
        const e = s + length - 1;
        if (e > end) break;
        if (kind(e + 1) !== 'work') continue;
        const work = [];
        let holiday = false;
        for (let d = s; d <= e; d++) {
          const k = kind(d);
          if (k === 'work') work.push(d);
          else if (k === 'holiday') holiday = true;
        }
        if (holiday && work.length >= 1 && work.length <= MAX_PTO_DAYS) candidates.push({ start: s, end: e, days: length, pto: work.length, work });
      }
    }
  }
  candidates.sort(byRank);
  candidates.forEach((c, i) => { c.rank = i; });

  const run = (chosen) => runLedger(start, end, new Set(chosen.flatMap((c) => c.work)), pays, o);

  let plan = [];
  for (;;) {
    const eligible = [];
    for (const c of candidates) {
      if (plan.includes(c)) continue;
      const hit = plan.filter((p) => overlaps(c, p));
      if (hit.some((p) => p.start < c.start || p.end > c.end)) continue;
      const addDays = c.days - hit.reduce((t, p) => t + p.days, 0);
      const addPto = c.pto - hit.reduce((t, p) => t + p.pto, 0);
      if (addPto <= 0 || addDays <= addPto) continue;
      eligible.push({ addDays, addPto, c, hit });
    }
    eligible.sort((a, b) => (b.addDays * a.addPto - a.addDays * b.addPto) || (a.c.rank - b.c.rank));
    let took = false;
    for (const { c, hit } of eligible) {
      const trial = [...plan.filter((p) => !hit.includes(p)), c];
      if (!run(trial).affordable) continue;
      plan = trial;
      took = true;
      break;
    }
    if (!took) break;
  }
  plan.sort((a, b) => a.start - b.start);
  const ledger = run(plan);

  const ideas = [];
  for (const c of candidates) {
    if (ideas.length === MAX_IDEAS) break;
    if (plan.some((p) => overlaps(c, p)) || ideas.some((p) => overlaps(c, p))) continue;
    ideas.push(c);
  }

  const holidayNames = (c) => {
    const list = [];
    for (let d = c.start; d <= c.end; d++) if (kind(d) === 'holiday') list.push(name(d));
    return list;
  };
  const toBreak = (c, balanceAfter) => ({
    start: iso(c.start), end: iso(c.end), days: c.days, ptoDays: c.pto, ptoHours: c.pto * o.hpd, holidays: holidayNames(c), balanceAfter,
  });

  const pto = new Set(plan.flatMap((c) => c.work));
  const days = [];
  for (let d = start; d <= end; d++) days.push({ date: iso(d), kind: pto.has(d) ? 'pto' : kind(d), payday: pays.has(d) });

  const trace = [
    { id: 'plan.perPaycheck', amount: o.per, source: null },
    { id: 'plan.accrued', amount: ledger.accrued, source: null },
  ];
  if (ledger.lost > EPSILON) trace.push({ id: 'plan.lostToCap', amount: ledger.lost, source: null });
  trace.push({ id: 'plan.used', amount: ledger.used, source: null });
  if (o.carry !== null) trace.push({ id: 'plan.forfeited', amount: ledger.forfeited, source: null });
  trace.push({ id: 'plan.endBalance', amount: ledger.end, source: null });

  return {
    start: iso(start),
    end: iso(end),
    holidays,
    paydays: payList.length,
    candidates: candidates.length,
    breaks: plan.map((c) => toBreak(c, ledger.after.get(c.work[c.work.length - 1]))),
    ideas: ideas.map((c) => toBreak(c, null)),
    daysOff: plan.reduce((t, c) => t + c.days, 0),
    ptoDays: plan.reduce((t, c) => t + c.pto, 0),
    ptoHours: ledger.used,
    accrued: ledger.accrued,
    lostToCap: ledger.lost,
    forfeited: ledger.forfeited,
    endBalance: ledger.end,
    days,
    trace,
  };
}
