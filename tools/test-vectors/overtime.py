"""Independent reference for data/test-vectors/overtime.json (the overtime pay calculator).

Written from the U.S. Department of Labor's "Overtime Pay" page and IRS Publication 15-T's pay periods, not from the
C# or JS code or from data/tax/2026/. Exact fractions.

Covered employees get overtime for hours worked over 40 in a workweek at not less than time and one-half their regular
rate (Fair Labor Standards Act, DOL "Overtime Pay"). The calculator takes an hourly rate, the hours worked in one
workweek, the overtime multiple the employer pays (time and one-half unless the user picks more, such as double time;
anything blank or below time and one-half counts as time and one-half, the federal minimum) and how often the worker
is paid.

- Regular hours are the first 40; overtime hours are the rest.
- Overtime rate = rate x the multiple, not rounded.
- The week's pay = rate x regular hours + overtime rate x overtime hours, rounded to the cent. Its overtime part is
  rounded to the cent on its own, and the regular part is the week's pay minus it, so the lines add up.
- The premium is the extra over straight time: rate x (multiple - 1) x overtime hours, to the cent.
- Per paycheck = the week's pay (unrounded) x 52 / paychecks a year (Pub 15-T Table 3), to the cent, the same as the
  paycheck calculator's gross pay for an hourly employee. Per year = the week's pay (unrounded) x 52, to the cent.
- Average hourly = the week's pay (unrounded) / hours worked; none with no hours.
- Blank, negative or non-numeric entries count as zero.

The trace ("Show the math") lists every step as {id, amount, source}, like the paycheck calculator's.

main() also checks that, at time and one-half, the per-paycheck figure equals federal.py's hourly gross pay, so the
overtime page and the paycheck pages agree.

Run: python tools/test-vectors/overtime.py > data/test-vectors/overtime.json
"""
import json
import os
import sys
from fractions import Fraction as F

PERIODS = {"weekly": 52, "biweekly": 26, "semimonthly": 24, "monthly": 12}  # Pub 15-T 2026, Table 3
WEEKS_PER_YEAR = 52
OVERTIME_AFTER_HOURS, FLSA_MULTIPLIER = 40, F(3, 2)  # DOL, Overtime Pay: over 40 in a workweek, time and one-half


def half_up(x, places=0):
    q = F(10) ** places
    return F(int(x * q + F(1, 2)), q) if x >= 0 else -half_up(-x, places)


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError):
        return F(0)
    return v if v > 0 else F(0)


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def expected(c):
    rate, hours = num(c.get("rate")), num(c.get("hours"))
    multiple = max(FLSA_MULTIPLIER, num(c.get("multiplier")))
    periods = PERIODS.get(c.get("frequency"), PERIODS["weekly"])
    regular_hours = min(hours, F(OVERTIME_AFTER_HOURS))
    overtime_hours = hours - regular_hours
    overtime_rate = rate * multiple
    overtime_exact = overtime_rate * overtime_hours
    weekly_exact = rate * regular_hours + overtime_exact
    weekly = half_up(weekly_exact, 2)
    overtime_pay = half_up(overtime_exact, 2)
    regular_pay = weekly - overtime_pay
    premium = half_up(rate * (multiple - 1) * overtime_hours, 2)
    per_paycheck = half_up(weekly_exact * WEEKS_PER_YEAR / periods, 2)
    yearly = half_up(weekly_exact * WEEKS_PER_YEAR, 2)
    trace = [
        step("overtime.hoursWorked", hours),
        step("overtime.regularHours", regular_hours, "dol-overtime"),
        step("overtime.overtimeHours", overtime_hours, "dol-overtime"),
        step("overtime.overtimeRate", overtime_rate, "dol-overtime"),
        step("overtime.regularPay", regular_pay),
        step("overtime.overtimePay", overtime_pay, "dol-overtime"),
        step("overtime.weeklyPay", weekly),
        step("overtime.perPaycheck", per_paycheck, "p15t"),
        step("overtime.yearlyPay", yearly),
    ]
    return {
        "regularHours": float(regular_hours), "overtimeHours": float(overtime_hours),
        "multiplier": float(multiple), "overtimeRate": float(round(overtime_rate, 6)),
        "regularPay": float(regular_pay), "overtimePay": float(overtime_pay), "overtimePremium": float(premium),
        "weeklyPay": float(weekly), "perPaycheck": float(per_paycheck), "yearlyPay": float(yearly),
        "averageHourly": None if hours == 0 else float(round(weekly_exact / hours, 6)),
        "trace": trace,
    }


def case(rate, hours, frequency="weekly", multiplier=None):
    c = {"rate": rate, "hours": hours, "frequency": frequency}
    if multiplier is not None:
        c["multiplier"] = multiplier
    return c


CASES = [
    ("$25/hour, 40 hours (no overtime)", case("25", "40")),
    ("$25/hour, 50 hours, time and a half", case("25", "50", multiplier="1.5")),
    ("$22.50/hour, 45 hours, biweekly", case("22.50", "45", "biweekly")),
    ("$18/hour, 50 hours, semimonthly", case("18", "50", "semimonthly")),
    ("$15.75/hour, 60 hours, monthly", case("15.75", "60", "monthly")),
    ("$22.37/hour, 47 hours (overtime rate in fractions of a cent)", case("22.37", "47")),
    ("$22.37/hour, 47 hours, semimonthly (paycheck rounds to the cent)", case("22.37", "47", "semimonthly")),
    ("$19.99/hour, 42.5 hours (quarter hours)", case("19.99", "42.5", "biweekly")),
    ("$30/hour, 50 hours, double time", case("30", "50", "biweekly", multiplier="2")),
    ("$16/hour, 25 hours (part time, no overtime)", case("16", "25")),
    ("$20/hour, 45 hours, multiple below time and a half counts as time and a half", case("20", "45", multiplier="1.25")),
    ("$20/hour, 45 hours, blank multiple", case("20", "45", multiplier="")),
    ("$20/hour, zero hours", case("20", "0")),
    ("blank rate, 45 hours", case("", "45")),
    ("$20/hour, negative hours", case("20", "-10")),
    ("$20/hour, 45 hours, unknown frequency counts as weekly", case("20", "45", "daily")),
]


def main():
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import federal  # the paycheck reference: at time and one-half, its hourly gross pay must match per paycheck
    for name, c in CASES:
        if max(FLSA_MULTIPLIER, num(c.get("multiplier"))) != FLSA_MULTIPLIER or c["frequency"] not in PERIODS:
            continue
        periods = PERIODS[c["frequency"]]
        pay, _ = federal.gross_pay({"type": "w2", "hourly": {"rate": c["rate"], "hoursPerWeek": c["hours"]}}, periods)
        got = F(str(expected(c)["perPaycheck"]))
        assert got == pay, f"{name}: overtime per paycheck {got}, paycheck gross {pay}"
    out = {"tolerance": 0.005, "cases": [{"name": n, "input": c, "expected": expected(c)} for n, c in CASES]}
    print(json.dumps(out, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
