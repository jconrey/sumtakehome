"""Independent reference for data/test-vectors/pto.json (the PTO calculator).

Written from IRS Publication 15-T (2026), not from the C# or JS code or from data/tax/2026/. Exact fractions.

No law sets how paid time off accrues: the U.S. Department of Labor says the Fair Labor Standards Act "does not require
payment for time not worked, such as vacations, sick leave or federal or other holidays", so the accrual rule is the
employer's. The calculator does the arithmetic for the two common kinds of policy, as the reader enters them:

- A yearly allowance, in hours or in days (days x hours in a workday), spread evenly over the year's paychecks.
- So many hours earned per so many hours worked (say 1 per 30), with hours worked a year = hours a week x weeks in a
  year.

Paychecks and weeks in a year are Publication 15-T's, Worksheet 1A, Table 3 (pay periods per year): weekly 52,
biweekly 26, semimonthly 24, monthly 12. An unknown frequency counts as weekly.

- Hours earned per paycheck = hours earned a year / paychecks a year. Nothing is rounded: no publication says how,
  and employers differ, so hours are shown to two places and never rounded in the math.
- Balance after N paychecks (whole paychecks; a fraction counts down) = balance now + per paycheck x N. With a cap
  (a maximum balance) above zero, the balance stops at the cap: hours earned = min(per paycheck x N, cap - balance
  now), never below zero, so a balance already at or over the cap earns nothing. "Capped" says the cap cut the
  accrual. Paychecks to reach the cap = the smallest whole number of paychecks whose accrual reaches it, when the
  balance is below the cap and something is earned.
- Days = hours / hours in a workday, when that's above zero.
- With an hourly rate: the balance is worth balance x rate and a year's PTO yearly hours x rate, each to the cent
  (half up).
- Blank, negative or non-numeric entries count as zero; a method other than "hours" is a yearly allowance, a unit
  other than "days" is hours.

The trace ("Show the math") lists every step as {id, amount, source}, like the other calculators'.

Run: python tools/test-vectors/pto.py > data/test-vectors/pto.json
"""
import json
import math
from fractions import Fraction as F

PERIODS = {"weekly": 52, "biweekly": 26, "semimonthly": 24, "monthly": 12}  # Pub 15-T, Worksheet 1A, Table 3


def half_up(x, places=0):
    q = F(10) ** places
    return F(int(x * q + F(1, 2)), q) if x >= 0 else -half_up(-x, places)


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError, ZeroDivisionError):
        return F(0)
    return v if v > 0 else F(0)


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def fl(x):
    return None if x is None else float(round(F(x), 6))


def expected(c):
    per_hour = c.get("method") == "hours"
    in_days = c.get("unit") == "days"
    day = num(c.get("hoursPerDay"))
    periods = PERIODS.get(c.get("frequency"), PERIODS["weekly"])
    weeks = PERIODS["weekly"]
    trace = []
    worked = None
    if per_hour:
        earn, per, week = num(c.get("earn")), num(c.get("per")), num(c.get("hoursPerWeek"))
        worked = week * weeks
        yearly = worked * earn / per if per > 0 else F(0)
        trace.append(step("pto.hoursWorked", worked, "p15t"))
        trace.append(step("pto.earnedHours", yearly))
    else:
        amount = num(c.get("amount"))
        yearly = amount * day if in_days else amount
        trace.append(step("pto.allowanceHours", yearly))
    per_paycheck = yearly / periods
    trace.append(step("pto.perPaycheck", per_paycheck, "p15t"))

    n = F(math.floor(num(c.get("paychecks"))))
    start = num(c.get("balance"))
    cap = num(c.get("cap"))
    uncapped = per_paycheck * n
    if cap > 0:
        accrued = max(F(0), min(uncapped, cap - start))
        capped = accrued < uncapped
        to_cap = math.ceil((cap - start) / per_paycheck) if start < cap and per_paycheck > 0 else None
    else:
        accrued, capped, to_cap = uncapped, False, None
    end = start + accrued
    trace.append(step("pto.accrued", accrued))
    trace.append(step("pto.balance", end))

    rate = num(c.get("rate"))
    value = half_up(end * rate, 2)
    yearly_value = half_up(yearly * rate, 2)
    if rate > 0:
        trace.append(step("pto.value", value))

    return {
        "hoursWorkedPerYear": fl(worked),
        "yearlyHours": fl(yearly),
        "perPaycheck": fl(per_paycheck),
        "paychecksPerYear": periods,
        "paychecks": float(n),
        "startBalance": float(start),
        "cap": float(cap),
        "accrued": fl(accrued),
        "balance": fl(end),
        "capped": capped,
        "paychecksToCap": to_cap,
        "yearlyDays": fl(yearly / day) if day > 0 else None,
        "balanceDays": fl(end / day) if day > 0 else None,
        "value": float(value),
        "yearlyValue": float(yearly_value),
        "trace": trace,
    }


def year(amount, unit="days", day="8", frequency="biweekly", balance="", cap="", paychecks="", rate=""):
    return {"method": "year", "amount": amount, "unit": unit, "hoursPerDay": day, "earn": "", "per": "",
            "hoursPerWeek": "", "frequency": frequency, "balance": balance, "cap": cap, "paychecks": paychecks,
            "rate": rate}


def hours(earn, per, week, day="8", frequency="biweekly", balance="", cap="", paychecks="", rate=""):
    return {"method": "hours", "amount": "", "unit": "", "hoursPerDay": day, "earn": earn, "per": per,
            "hoursPerWeek": week, "frequency": frequency, "balance": balance, "cap": cap, "paychecks": paychecks,
            "rate": rate}


CASES = [
    ("15 days a year, 8-hour days, biweekly", year("15")),
    ("120 hours a year, semimonthly, 10 paychecks from 16 hours", year("120", "hours", frequency="semimonthly", balance="16", paychecks="10")),
    ("10 days a year, weekly, at $22.50 an hour", year("10", frequency="weekly", balance="40", paychecks="13", rate="22.50")),
    ("20 days a year, monthly, 7.5-hour days", year("20", day="7.5", frequency="monthly", paychecks="6")),
    ("15 days a year, biweekly, 200-hour cap reached", year("15", balance="180", cap="200", paychecks="10", rate="30")),
    ("15 days a year, biweekly, cap not yet reached", year("15", balance="20", cap="200", paychecks="5")),
    ("Cap reached exactly on the 10th paycheck", year("120", "hours", frequency="semimonthly", balance="16", cap="66", paychecks="10")),
    ("Balance over the cap earns nothing", year("15", balance="210", cap="200", paychecks="4", rate="25")),
    ("1 hour per 30 worked, 40 hours a week, biweekly", hours("1", "30", "40")),
    ("1 hour per 40 worked, 32 hours a week, weekly, 26 paychecks at $18", hours("1", "40", "32", frequency="weekly", balance="8", paychecks="26", rate="18")),
    ("0.0385 hours per hour worked, 40 hours a week, semimonthly", hours("0.0385", "1", "40", frequency="semimonthly", paychecks="12")),
    ("1 per 30 worked with a 48-hour cap", hours("1", "30", "40", balance="30", cap="48", paychecks="10")),
    ("Fractional paychecks count down", year("80", "hours", frequency="biweekly", paychecks="3.9")),
    ("Days with no workday length", year("15", day="")),
    ("Per hour worked with nothing per", hours("1", "", "40")),
    ("Unknown frequency counts as weekly", year("52", "hours", frequency="daily")),
    ("Nothing entered", year("", unit="", day="", frequency="")),
    ("Negative and non-numeric entries count as zero", year("-5", day="abc", balance="-3", paychecks="x", rate="-1")),
]


def main():
    out = []
    for name, c in CASES:
        out.append({"name": name, "input": c, "expected": expected(c)})
    print(json.dumps({"tolerance": 0.005, "cases": out}, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
