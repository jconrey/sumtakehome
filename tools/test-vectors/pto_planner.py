"""Independent reference for data/test-vectors/pto-planner.json (the PTO calculator's time-off planner).

Written from 5 U.S.C. 6103 and OPM's Federal Holidays page, not from the C# or JS code or from data/tax/2026/. Exact
fractions for hours.

Holidays
- The legal public holidays, 5 U.S.C. 6103(a): New Year's Day, January 1; Birthday of Martin Luther King, Jr., the
  third Monday in January; Washington's Birthday, the third Monday in February; Memorial Day, the last Monday in May;
  Juneteenth National Independence Day, June 19; Independence Day, July 4; Labor Day, the first Monday in September;
  Columbus Day, the second Monday in October; Veterans Day, November 11; Thanksgiving Day, the fourth Thursday in
  November; Christmas Day, December 25.
- Weekends (OPM): "If a holiday falls on a Saturday, for most Federal employees, the preceding Friday will be treated
  as a holiday"; "If a holiday falls on a Sunday, for most Federal employees, the following Monday will be treated as
  a holiday". The reader can turn this off ("none"): a weekend holiday then gives no extra day off.
- Employer holidays (not law): day after Thanksgiving; Christmas Eve (the day before December 25); New Year's Eve (the
  day before January 1); Good Friday (two days before Easter Sunday, Gregorian computus). They move off weekends the
  same way when moving is on. Custom dates the reader adds never move.
- Two holidays on one date count once; their names are joined with " and " (federal order, then employer order, then
  custom, named "Your day off").
- Checked here against OPM's published 2026 and 2027 schedules (golden cases, below).

The plan
- 365 days from the start date (the page passes today; the engine never reads a clock). Saturdays and Sundays are
  weekend days; a weekday holiday or custom date is a holiday; every other day is a workday (Monday to Friday).
- Paydays: weekly or biweekly, every 7 or 14 days on the schedule through the next payday the reader gives (when blank
  or not a date, the first Friday on or after the start), from the first such day on or after the start; semimonthly on the 15th and the last day of
  each month; monthly on the last day. An unknown frequency counts as weekly.
- Ledger, one day at a time: on a payday add the PTO per paycheck, but never above the cap (zero = no cap; hours that
  don't fit are "lost to the cap"); on each PTO day subtract the hours in a workday; after December 31, cut the balance
  to the carryover limit (blank = no limit; what's cut is "forfeited").
- A plan is affordable when, after every PTO day, the balance is at least the reserve the reader keeps.
- Breaks: every run of days [s, e] inside the 365 days whose day before and day after are workdays (days outside
  the 365 are classified the same way), at most 16 days long, that contains a holiday and 1 to 9 workdays (the PTO
  days). Its efficiency is days / PTO days. Ranked by efficiency (high first), then days (long first), then start
  date (early first).
- Choosing: repeat. A candidate is eligible when every chosen break it overlaps lies wholly inside it; it would
  replace those. Its added days and added PTO days are its own less those of the breaks it replaces; it must add PTO
  days and more days than PTO days. Order eligible candidates by added days / added PTO days (high first), then by the
  ranking above; take the first whose plan stays affordable. Stop when none is. Without hours in a workday, there is no
  plan.
- More ideas: the ranked candidates that overlap no chosen break, skipping any that overlap an idea already listed,
  up to 8.
- Blank, negative or non-numeric entries count as zero (carryover: blank or not a number means no limit).

Run: python tools/test-vectors/pto_planner.py > data/test-vectors/pto-planner.json
"""
import json
from datetime import date, timedelta
from fractions import Fraction as F

DAY = timedelta(days=1)
HORIZON = 365
MAX_DAYS = 16
MAX_PTO = 9
MAX_IDEAS = 8

MON, TUE, WED, THU, FRI, SAT, SUN = range(7)

# 5 U.S.C. 6103(a), in the statute's order.
FEDERAL = [
    ("new-years", "New Year's Day", lambda y: date(y, 1, 1)),
    ("mlk", "Martin Luther King Jr. Day", lambda y: nth(y, 1, MON, 3)),
    ("presidents", "Washington's Birthday (Presidents Day)", lambda y: nth(y, 2, MON, 3)),
    ("memorial", "Memorial Day", lambda y: last(y, 5, MON)),
    ("juneteenth", "Juneteenth", lambda y: date(y, 6, 19)),
    ("independence", "Independence Day", lambda y: date(y, 7, 4)),
    ("labor", "Labor Day", lambda y: nth(y, 9, MON, 1)),
    ("columbus", "Columbus Day", lambda y: nth(y, 10, MON, 2)),
    ("veterans", "Veterans Day", lambda y: date(y, 11, 11)),
    ("thanksgiving", "Thanksgiving", lambda y: nth(y, 11, THU, 4)),
    ("christmas", "Christmas Day", lambda y: date(y, 12, 25)),
]
EMPLOYER = [
    ("day-after-thanksgiving", "Day after Thanksgiving", lambda y: nth(y, 11, THU, 4) + DAY),
    ("christmas-eve", "Christmas Eve", lambda y: date(y, 12, 24)),
    ("new-years-eve", "New Year's Eve", lambda y: date(y, 1, 1) - DAY),
    ("good-friday", "Good Friday", lambda y: easter(y) - 2 * DAY),
]
ALL = FEDERAL + EMPLOYER
FEDERAL_KEYS = [k for k, _, _ in FEDERAL]

# OPM, Federal Holidays: the 2026 and 2027 holiday schedules (observed dates).
OPM = {
    2026: ["2026-01-01", "2026-01-19", "2026-02-16", "2026-05-25", "2026-06-19", "2026-07-03", "2026-09-07",
           "2026-10-12", "2026-11-11", "2026-11-26", "2026-12-25"],
    2027: ["2027-01-01", "2027-01-18", "2027-02-15", "2027-05-31", "2027-06-18", "2027-07-05", "2027-09-06",
           "2027-10-11", "2027-11-11", "2027-11-25", "2027-12-24"],
}


def nth(y, m, wd, n):
    d = date(y, m, 1)
    d += ((wd - d.weekday()) % 7) * DAY
    return d + (n - 1) * 7 * DAY


def last(y, m, wd):
    d = (date(y + 1, 1, 1) if m == 12 else date(y, m + 1, 1)) - DAY
    return d - ((d.weekday() - wd) % 7) * DAY


def easter(y):
    """Gregorian Easter Sunday (Gauss's method with the Lichtenberg corrections)."""
    k = y // 100
    m = 15 + (3 * k + 3) // 4 - (8 * k + 13) // 25
    s = 2 - (3 * k + 3) // 4
    a = y % 19
    d = (19 * a + m) % 30
    r = (d + a // 11) // 29
    og = 21 + d - r
    sz = 7 - (y + y // 4 + s) % 7
    oe = 7 - (og - sz) % 7
    return date(y, 3, 1) + (og + oe - 1) * DAY


def observed(d):
    if d.weekday() == SAT:
        return d - DAY
    if d.weekday() == SUN:
        return d + DAY
    return d


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError, ZeroDivisionError):
        return F(0)
    return v if v > 0 else F(0)


def limit(v):
    """Carryover: blank or not a number means no limit; negative counts as zero."""
    if v is None or str(v).strip() == "":
        return None
    try:
        v = F(str(v))
    except (TypeError, ValueError, ZeroDivisionError):
        return None
    return v if v > 0 else F(0)


def parse_date(v):
    try:
        return date.fromisoformat(str(v)) if v and len(str(v)) == 10 else None
    except ValueError:
        return None


def holiday_map(keys, custom, shift, y0, y1):
    """date -> [names], every year y0..y1, in name order (federal, employer, custom)."""
    names = {}
    for key, name, rule in ALL:
        if key not in keys:
            continue
        for y in range(y0, y1 + 1):
            d = rule(y)
            if shift:
                d = observed(d)
            names.setdefault(d, [])
            if name not in names[d]:
                names[d].append(name)
    for c in custom:
        d = parse_date(c)
        if d is not None and "Your day off" not in names.setdefault(d, []):
            names[d].append("Your day off")
    return names


def check_opm():
    for year, want in OPM.items():
        got = sorted(observed(rule(year)).isoformat() for _, _, rule in FEDERAL)
        assert got == want, (year, got, want)
    assert easter(2026) == date(2026, 4, 5) and easter(2027) == date(2027, 3, 28)


def paydays(start, end, frequency, next_payday):
    out = []
    if frequency == "semimonthly" or frequency == "monthly":
        y, m = start.year, start.month
        while date(y, m, 1) <= end:
            lastday = (date(y + 1, 1, 1) if m == 12 else date(y, m + 1, 1)) - DAY
            for d in ([date(y, m, 15), lastday] if frequency == "semimonthly" else [lastday]):
                if start <= d <= end:
                    out.append(d)
            y, m = (y + 1, 1) if m == 12 else (y, m + 1)
        return out
    step = 14 if frequency == "biweekly" else 7
    p = parse_date(next_payday)
    if p is None:
        p = start + ((FRI - start.weekday()) % 7) * DAY
    while p < start:
        p += step * DAY
    while p - step * DAY >= start:
        p -= step * DAY
    while p <= end:
        out.append(p)
        p += step * DAY
    return out


def plan(inp):
    start = parse_date(inp.get("start"))
    end = start + (HORIZON - 1) * DAY
    shift = inp.get("weekend") != "none"
    keys = set(inp.get("holidays") or [])
    custom = inp.get("custom") or []
    per = num(inp.get("perPaycheck"))
    hpd = num(inp.get("hoursPerDay"))
    balance = num(inp.get("balance"))
    cap = num(inp.get("cap"))
    carry = limit(inp.get("carryover"))
    reserve = num(inp.get("reserve"))
    freq = inp.get("frequency") if inp.get("frequency") in ("weekly", "biweekly", "semimonthly", "monthly") else "weekly"

    names = holiday_map(keys, custom, shift, start.year - 1, end.year + 1)

    def kind(d):
        if d.weekday() >= SAT:
            return "weekend"
        return "holiday" if d in names else "work"

    holidays = [{"date": d.isoformat(), "name": " and ".join(names[d])} for d in sorted(names) if start <= d <= end]
    pays = set(paydays(start, end, freq, inp.get("nextPayday")))

    cands = []
    if hpd > 0:
        s = start
        while s <= end:
            if kind(s - DAY) == "work":
                for length in range(1, MAX_DAYS + 1):
                    e = s + (length - 1) * DAY
                    if e > end:
                        break
                    if kind(e + DAY) != "work":
                        continue
                    days = [s + i * DAY for i in range(length)]
                    work = [d for d in days if kind(d) == "work"]
                    if 1 <= len(work) <= MAX_PTO and any(kind(d) == "holiday" for d in days):
                        cands.append({"s": s, "e": e, "days": length, "pto": len(work), "work": work})
            s += DAY
    cands.sort(key=lambda c: (-F(c["days"], c["pto"]), -c["days"], c["s"]))
    rank = {id(c): i for i, c in enumerate(cands)}

    def ledger(chosen):
        pto = {d for c in chosen for d in c["work"]}
        bal, accrued, lost, used, forfeited = balance, F(0), F(0), F(0), F(0)
        after = {}
        ok = True
        d = start
        while d <= end:
            if d in pays:
                add = per if cap == 0 else max(F(0), min(per, cap - bal))
                bal += add
                accrued += add
                lost += per - add
            if d in pto:
                bal -= hpd
                used += hpd
                after[d] = bal
                if bal < reserve:
                    ok = False
            if d.month == 12 and d.day == 31 and carry is not None and bal > carry:
                forfeited += bal - carry
                bal = carry
            d += DAY
        return ok, {"accrued": accrued, "lost": lost, "used": used, "forfeited": forfeited, "end": bal, "after": after}

    def overlaps(a, b):
        return a["s"] <= b["e"] and b["s"] <= a["e"]

    chosen = []
    while True:
        eligible = []
        for c in cands:
            if any(x is c for x in chosen):
                continue
            hit = [x for x in chosen if overlaps(c, x)]
            if any(not (c["s"] <= x["s"] and x["e"] <= c["e"]) for x in hit):
                continue
            add_days = c["days"] - sum(x["days"] for x in hit)
            add_pto = c["pto"] - sum(x["pto"] for x in hit)
            if add_pto <= 0 or add_days <= add_pto:
                continue
            eligible.append((-F(add_days, add_pto), rank[id(c)], c, hit))
        eligible.sort(key=lambda t: (t[0], t[1]))
        for _, _, c, hit in eligible:
            trial = [x for x in chosen if not any(x is h for h in hit)] + [c]
            if ledger(trial)[0]:
                chosen = trial
                break
        else:
            break
    chosen.sort(key=lambda c: c["s"])
    _, led = ledger(chosen)

    ideas = []
    for c in cands:
        if len(ideas) == MAX_IDEAS:
            break
        if any(overlaps(c, x) for x in chosen) or any(overlaps(c, x) for x in ideas):
            continue
        ideas.append(c)

    def holiday_names(c):
        out = []
        d = c["s"]
        while d <= c["e"]:
            if kind(d) == "holiday":
                out.append(" and ".join(names[d]))
            d += DAY
        return out

    breaks = [{
        "start": c["s"].isoformat(), "end": c["e"].isoformat(), "days": c["days"], "ptoDays": c["pto"],
        "ptoHours": fl(c["pto"] * hpd), "holidays": holiday_names(c), "balanceAfter": fl(led["after"][c["work"][-1]]),
    } for c in chosen]

    trace = [step("plan.perPaycheck", per), step("plan.accrued", led["accrued"])]
    if led["lost"] > 0:
        trace.append(step("plan.lostToCap", led["lost"]))
    trace.append(step("plan.used", led["used"]))
    if carry is not None:
        trace.append(step("plan.forfeited", led["forfeited"]))
    trace.append(step("plan.endBalance", led["end"]))

    return {
        "start": start.isoformat(),
        "end": end.isoformat(),
        "holidays": holidays,
        "paydays": len(pays),
        "candidates": len(cands),
        "breaks": breaks,
        "ideas": [{"start": c["s"].isoformat(), "end": c["e"].isoformat(), "days": c["days"], "ptoDays": c["pto"],
                   "ptoHours": fl(c["pto"] * hpd), "holidays": holiday_names(c), "balanceAfter": None} for c in ideas],
        "daysOff": sum(c["days"] for c in chosen),
        "ptoDays": sum(c["pto"] for c in chosen),
        "ptoHours": fl(led["used"]),
        "accrued": fl(led["accrued"]),
        "lostToCap": fl(led["lost"]),
        "forfeited": fl(led["forfeited"]),
        "endBalance": fl(led["end"]),
        "trace": trace,
    }


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def fl(x):
    return float(round(F(x), 6))


FED = FEDERAL_KEYS
FED_PLUS = FEDERAL_KEYS + ["day-after-thanksgiving"]
CORE = ["new-years", "memorial", "independence", "labor", "thanksgiving", "christmas"]


def case(name, **inp):
    base = {"start": "2026-11-12", "holidays": FED, "custom": [], "weekend": "shift", "perPaycheck": "4.62",
            "frequency": "biweekly", "nextPayday": "2026-11-20", "balance": "40", "cap": "", "hoursPerDay": "8",
            "carryover": "", "reserve": ""}
    base.update(inp)
    return {"name": name, "input": base, "expected": plan(base)}


CASES = [
    case("federal holidays, biweekly, 40 hours now"),
    case("calendar 2026 shows OPM's 2026 dates", start="2026-01-01", balance="0", nextPayday="2026-01-02"),
    case("calendar 2027 shows OPM's 2027 dates and New Year's 2028 on Friday, December 31",
         start="2027-01-01", balance="0", nextPayday="2027-01-08"),
    case("weekend holidays not moved: July 4, 2026 is a Saturday", start="2026-06-01", weekend="none",
         nextPayday="2026-06-05"),
    case("employer holidays and custom dates, Christmas Eve and Christmas on one Friday in 2027",
         holidays=FED_PLUS + ["christmas-eve", "new-years-eve", "good-friday"],
         custom=["2027-03-15", "2027-08-20", "not a date"], start="2027-01-01", nextPayday="2027-01-08"),
    case("the big six with a large balance builds long breaks", holidays=CORE, balance="160", perPaycheck="6.15"),
    case("no holidays: no breaks", holidays=[]),
    case("no workday length: no plan", hoursPerDay=""),
    case("nothing saved and nothing earned: no plan", balance="0", perPaycheck="0"),
    case("cap: spending makes room to keep earning", balance="200", cap="200", perPaycheck="6.15"),
    case("use it or lose it at year end", start="2026-01-05", balance="120", carryover="40", nextPayday="2026-01-09"),
    case("no carryover at all", start="2026-01-05", balance="24", carryover="0", nextPayday="2026-01-09"),
    case("keep a reserve of 40 hours", balance="64", reserve="40"),
    case("ten-hour days", hoursPerDay="10", balance="60", perPaycheck="5"),
    case("weekly pay, blank next payday starts the first Friday", frequency="weekly", nextPayday="", perPaycheck="2.31"),
    case("biweekly, next payday given in the past rolls forward", nextPayday="2026-10-09"),
    case("semimonthly pay", frequency="semimonthly", perPaycheck="5", nextPayday=""),
    case("monthly pay", frequency="monthly", perPaycheck="10", nextPayday=""),
    case("unknown frequency counts as weekly", frequency="daily", perPaycheck="2.31", nextPayday="2026-11-13"),
    case("negative and non-numeric entries count as zero", balance="-8", perPaycheck="lots", reserve="-4",
         carryover="none"),
]

if __name__ == "__main__":
    check_opm()
    print(json.dumps({"tolerance": 1e-6, "cases": CASES}, indent=2))
