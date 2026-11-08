"""Independent reference for data/test-vectors/weighted-overtime.json (the weighted overtime calculator).

Written from the Code of Federal Regulations and the U.S. Department of Labor, not from the C# or JS code or from
data/tax/2026/. Exact fractions.

- 29 CFR 778.109: the regular rate is an hourly rate, total pay for the workweek divided by the hours worked.
- 29 CFR 778.115: with two or more rates in one workweek, the regular rate is their weighted average: earnings at all
  rates added together, divided by the total hours worked at all jobs.
- 29 CFR 778.110(b): a production bonus for the week is added to those earnings before dividing ($12 x 46 hours plus a
  $46 bonus = $598, / 46 = $13 regular rate), and each overtime hour then adds one-half the regular rate ($637 total).
- DOL "Overtime Pay": overtime is hours over 40 in a workweek, at not less than time and one-half the regular rate.

The calculator takes up to a few rows of (hourly rate, hours at that rate) for one workweek and the week's other pay
that counts toward the regular rate (non-discretionary bonuses, commissions, shift premiums paid as a sum).

- Straight-time earnings = sum of rate x hours + other pay. Total hours = sum of hours.
- Regular rate = straight-time earnings / total hours, not rounded; none with no hours.
- Overtime hours = total hours over 40.
- Overtime premium rate = regular rate x (1.5 - 1), the "half"; premium = that x overtime hours, to the cent.
- The week's pay = straight-time earnings + premium (unrounded), to the cent; straight-time pay shown = the week's pay
  minus the rounded premium, so the lines add up.
- The overtime rate (regular rate x 1.5) is shown for reference, not rounded.
- Blank, negative or non-numeric entries count as zero.

The trace ("Show the math") lists every step as {id, amount, source}, like the other calculators'.

main() checks the three worked examples in the sources to the cent:
- 29 CFR 778.110(a): $12 an hour, 46 hours: $588 for the week.
- 29 CFR 778.110(b): the same plus a $46 bonus: regular rate $13, $637 for the week.
- DOL Fact Sheet #23: $405 for 45 hours ($9 an hour): regular rate $9.00, $22.50 of additional overtime pay.

Run: python tools/test-vectors/weighted_overtime.py > data/test-vectors/weighted-overtime.json
"""
import json
from fractions import Fraction as F

OVERTIME_AFTER_HOURS, FLSA_MULTIPLIER = 40, F(3, 2)  # DOL, Overtime Pay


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
    rows = [(num(r.get("rate")), num(r.get("hours"))) for r in c.get("rows", [])]
    other = num(c.get("otherPay"))
    rate_pay = sum((rate * hours for rate, hours in rows), F(0))
    hours = sum((h for _, h in rows), F(0))
    straight_exact = rate_pay + other
    regular_rate = straight_exact / hours if hours > 0 else None
    overtime_hours = max(F(0), hours - OVERTIME_AFTER_HOURS)
    half = (regular_rate or F(0)) * (FLSA_MULTIPLIER - 1)
    premium_exact = half * overtime_hours
    weekly = half_up(straight_exact + premium_exact, 2)
    premium = half_up(premium_exact, 2)
    straight = weekly - premium
    trace = [
        step("weighted.ratePay", rate_pay, "cfr-778-115"),
        step("weighted.otherPay", other, "cfr-778-110"),
        step("weighted.straightPay", straight),
        step("weighted.hoursWorked", hours),
        step("weighted.regularRate", regular_rate or 0, "cfr-778-115"),
        step("weighted.overtimeHours", overtime_hours, "dol-overtime"),
        step("weighted.halfRate", half, "cfr-778-110"),
        step("weighted.overtimePremium", premium, "cfr-778-110"),
        step("weighted.weeklyPay", weekly),
    ]
    return {
        "hoursWorked": float(hours), "overtimeHours": float(overtime_hours),
        "regularRate": None if regular_rate is None else float(round(regular_rate, 6)),
        "overtimeRate": None if regular_rate is None else float(round(regular_rate * FLSA_MULTIPLIER, 6)),
        "straightPay": float(straight), "overtimePremium": float(premium), "weeklyPay": float(weekly),
        "trace": trace,
    }


def case(*rows, other=None):
    c = {"rows": [{"rate": r, "hours": h} for r, h in rows]}
    if other is not None:
        c["otherPay"] = other
    return c


CASES = [
    ("29 CFR 778.110(a): $12/hour, 46 hours", case(("12", "46"))),
    ("29 CFR 778.110(b): $12/hour, 46 hours, $46 bonus", case(("12", "46"), other="46")),
    ("DOL Fact Sheet #23: $9/hour, 45 hours", case(("9", "45"))),
    ("Two rates: $20 for 30 hours, $25 for 15 hours", case(("20", "30"), ("25", "15"))),
    ("Two rates, no overtime: $18 for 20 hours, $22 for 20 hours", case(("18", "20"), ("22", "20"))),
    ("Three rates and a $75 shift bonus, 52 hours", case(("17.50", "24"), ("21", "16"), ("26.25", "12"), other="75")),
    ("Two rates, quarter hours: $19.99 for 32.5 hours, $24.37 for 9.75 hours", case(("19.99", "32.5"), ("24.37", "9.75"))),
    ("Two rates with an empty middle row", case(("20", "30"), ("", ""), ("25", "15"))),
    ("Bonus only, no hours", case(("", ""), other="100")),
    ("Nothing entered", case(("", ""))),
    ("Negative hours and rate count as zero", case(("20", "-5"), ("-10", "50"), ("15", "45"))),
]

GOLDEN = {  # from the sources' own worked examples
    "29 CFR 778.110(a): $12/hour, 46 hours": {"weeklyPay": 588},
    "29 CFR 778.110(b): $12/hour, 46 hours, $46 bonus": {"regularRate": 13, "weeklyPay": 637},
    "DOL Fact Sheet #23: $9/hour, 45 hours": {"regularRate": 9, "overtimePremium": F("22.50")},
}


def main():
    out = []
    for name, c in CASES:
        e = expected(c)
        for key, want in GOLDEN.get(name, {}).items():
            assert F(str(e[key])) == want, f"{name}: {key} {e[key]}, the source says {want}"
        out.append({"name": name, "input": c, "expected": e})
    print(json.dumps({"tolerance": 0.005, "cases": out}, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
