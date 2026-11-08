"""Independent reference for data/test-vectors/double-time.json (the double time calculator).

Written from the U.S. Department of Labor and the California Labor Commissioner, not from the C# or JS code or from
data/tax/2026/. Exact fractions.

- DOL "Overtime Pay": overtime is paid at not less than time and one-half the regular rate. "The FLSA does not require
  extra pay for weekend or night work or double time pay."
- California DIR, Overtime FAQ: double time is "Double the employee's regular rate of pay".

The calculator takes an hourly rate and the hours already sorted into regular, time-and-a-half and double-time hours
(the way a pay stub or a schedule lists them); it doesn't decide which hours are overtime.

- Time-and-a-half rate = rate x 1.5; double-time rate = rate x 2, neither rounded.
- Time-and-a-half pay = rate x 1.5 x those hours, to the cent; double-time pay likewise at x 2.
- Total pay = regular + time-and-a-half + double-time pay (all unrounded), to the cent; regular pay shown = total minus
  the two rounded overtime lines, so the lines add up.
- Hours worked = all three added; the average hourly rate (total pay unrounded / hours) is shown, none with no hours.
- Blank, negative or non-numeric entries count as zero.

The trace ("Show the math") lists every step as {id, amount, source}, like the other calculators'.

main() checks the one worked example in the sources to the cent:
- DLSE Form 55 (Overtime Worksheet): $10 an hour gives an overtime rate of $15 and a double-time rate of $20.

Run: python tools/test-vectors/double_time.py > data/test-vectors/double-time.json
"""
import json
from fractions import Fraction as F

OVERTIME_MULTIPLIER = F(3, 2)  # DOL, Overtime Pay
DOUBLE_TIME_MULTIPLIER = F(2)  # California DIR, Overtime FAQ: "Double the employee's regular rate of pay"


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
    rate = num(c.get("rate"))
    regular_hours, overtime_hours, double_hours = (num(c.get(k)) for k in ("regularHours", "overtimeHours", "doubleTimeHours"))
    hours = regular_hours + overtime_hours + double_hours
    overtime_rate = rate * OVERTIME_MULTIPLIER
    double_rate = rate * DOUBLE_TIME_MULTIPLIER
    overtime_exact = overtime_rate * overtime_hours
    double_exact = double_rate * double_hours
    total_exact = rate * regular_hours + overtime_exact + double_exact
    total = half_up(total_exact, 2)
    overtime_pay = half_up(overtime_exact, 2)
    double_pay = half_up(double_exact, 2)
    regular_pay = total - overtime_pay - double_pay
    trace = [
        step("doubletime.hoursWorked", hours),
        step("doubletime.overtimeRate", overtime_rate, "dol-overtime"),
        step("doubletime.doubleTimeRate", double_rate, "dir-overtime"),
        step("doubletime.regularPay", regular_pay),
        step("doubletime.overtimePay", overtime_pay, "dol-overtime"),
        step("doubletime.doubleTimePay", double_pay, "dir-overtime"),
        step("doubletime.totalPay", total),
    ]
    return {
        "hoursWorked": float(hours), "regularHours": float(regular_hours), "overtimeHours": float(overtime_hours),
        "doubleTimeHours": float(double_hours),
        "overtimeRate": float(round(overtime_rate, 6)), "doubleTimeRate": float(round(double_rate, 6)),
        "regularPay": float(regular_pay), "overtimePay": float(overtime_pay), "doubleTimePay": float(double_pay),
        "totalPay": float(total),
        "averageHourly": None if hours == 0 else float(round(total_exact / hours, 6)),
        "trace": trace,
    }


def case(rate, regular="", overtime="", double=""):
    return {"rate": rate, "regularHours": regular, "overtimeHours": overtime, "doubleTimeHours": double}


CASES = [
    ("DLSE Form 55: $10/hour, 1 hour of each", case("10", "1", "1", "1")),
    ("$25/hour, 8 hours of double time", case("25", "", "", "8")),
    ("$25/hour: 40 regular, 8 time and a half, 4 double time", case("25", "40", "8", "4")),
    ("$30/hour: 40 regular, 4 double time", case("30", "40", "", "4")),
    ("$18.75/hour: 32 regular, 6 time and a half, 2.5 double time", case("18.75", "32", "6", "2.5")),
    ("$22.37/hour, quarter hours: 38.25 regular, 7.75 time and a half, 1.25 double time", case("22.37", "38.25", "7.75", "1.25")),
    ("$20/hour: 45 regular hours, no overtime entered", case("20", "45")),
    ("Rate only, no hours", case("25")),
    ("Nothing entered", case("")),
    ("Negative and non-numeric entries count as zero", case("20", "-8", "abc", "4")),
]

GOLDEN = {  # from the source's own worked example
    "DLSE Form 55: $10/hour, 1 hour of each": {"overtimeRate": 15, "doubleTimeRate": 20},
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
