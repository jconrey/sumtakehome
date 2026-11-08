"""Independent reference for data/test-vectors/california-overtime.json (the California overtime calculator).

Written from the California Labor Commissioner's publications, not from the C# or JS code or from data/tax/2026/.
Exact fractions.

- DIR "Overtime" FAQ: one and one-half times the regular rate for hours over 8 up to and including 12 in a workday and
  for the first 8 hours on the seventh consecutive day of work in a workweek; double the regular rate for hours over
  12 in a workday and for hours over 8 on the seventh consecutive day.
- DLSE Form 55 instructions: time and one-half for "hours in excess of 40 regular hours in a workweek", so hours
  already paid as daily overtime or double time don't count again toward the 40. A workday is a 24-hour period
  (Labor Code 500(a)); a workweek is seven consecutive days (500(b)).
- DLSE Manual 48.1.3.2: the seventh consecutive day must fall in the same workweek; seven 8-hour days that start
  mid-week earn no seventh-day premium. So the seventh-day rule applies only when all seven days of the workweek
  have hours, and then only to the seventh.
- Federal comparison (DOL "Overtime Pay"): time and one-half for hours over 40 in the workweek, nothing daily.

The calculator takes one hourly rate and the hours worked on each of the seven days of one workweek, in order.

- Each day's hours are capped at 24. Blank, negative or non-numeric entries count as zero.
- Days 1-6 (and day 7 if not all seven were worked): regular = up to 8; overtime = over 8 up to 12; double = over 12.
- Day 7 when all seven days were worked: overtime = up to 8; double = over 8.
- Weekly overtime = regular hours over 40; they move from regular to overtime.
- Overtime rate = rate x 1.5 and double-time rate = rate x 2, not rounded.
- The week's pay (unrounded total) is rounded to the cent; overtime pay and double-time pay are each rounded, and
  regular pay is the week's pay minus both, so the lines add up.
- Federal pay = rate x hours up to 40 + rate x 1.5 x hours over 40, to the cent; the California extra is the difference.

main() checks the worked examples in the sources:
- DLSE Manual 48.1.2.1: a 16-hour workday is 8 regular hours, 4 at time and one-half and 4 at double time.
- DLSE Manual 48.1.3.2: five 8-hour days, Wednesday to Sunday of a Monday workweek: no overtime.
- DIR FAQ: 8 hours on Monday to Thursday and Saturday (Friday off sick): 40 hours, no overtime.
- DLSE Form 55: $10.00 an hour is $15.00 overtime and $20.00 double time.

Run: python tools/test-vectors/california_overtime.py > data/test-vectors/california-overtime.json
"""
import json
from fractions import Fraction as F

DAILY_OT_AFTER, DAILY_DT_AFTER, SEVENTH_DT_AFTER = 8, 12, 8  # DIR Overtime FAQ
WEEKLY_REGULAR = 40  # DLSE Form 55: over 40 regular hours
WORKDAY_HOURS, WORKWEEK_DAYS = 24, 7  # Labor Code 500(a), (b), via DLSE Form 55
OT, DT = F(3, 2), F(2)
FEDERAL_AFTER = 40  # DOL Overtime Pay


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
    raw = list(c.get("days", []))[:WORKWEEK_DAYS]
    days = [min(num(h), F(WORKDAY_HOURS)) for h in raw] + [F(0)] * (WORKWEEK_DAYS - len(raw))
    seventh = all(h > 0 for h in days)
    per_day = []
    daily_ot = daily_dt = seventh_ot = seventh_dt = F(0)
    for i, h in enumerate(days):
        if seventh and i == WORKWEEK_DAYS - 1:
            ot, dt = min(h, F(SEVENTH_DT_AFTER)), max(F(0), h - SEVENTH_DT_AFTER)
            reg = F(0)
            seventh_ot, seventh_dt = ot, dt
        else:
            reg = min(h, F(DAILY_OT_AFTER))
            ot = min(max(F(0), h - DAILY_OT_AFTER), F(DAILY_DT_AFTER - DAILY_OT_AFTER))
            dt = max(F(0), h - DAILY_DT_AFTER)
            daily_ot += ot
            daily_dt += dt
        per_day.append({"regular": float(reg), "overtime": float(ot), "doubleTime": float(dt)})
    hours = sum(days, F(0))
    daily_regular = sum((F(str(d["regular"])) for d in per_day), F(0))
    weekly_ot = max(F(0), daily_regular - WEEKLY_REGULAR)
    regular_hours = daily_regular - weekly_ot
    overtime_hours = daily_ot + seventh_ot + weekly_ot
    double_hours = daily_dt + seventh_dt
    ot_rate, dt_rate = rate * OT, rate * DT
    ot_exact, dt_exact = ot_rate * overtime_hours, dt_rate * double_hours
    weekly = half_up(rate * regular_hours + ot_exact + dt_exact, 2)
    ot_pay, dt_pay = half_up(ot_exact, 2), half_up(dt_exact, 2)
    regular_pay = weekly - ot_pay - dt_pay
    federal = half_up(rate * min(hours, F(FEDERAL_AFTER)) + rate * OT * max(F(0), hours - FEDERAL_AFTER), 2)
    trace = [
        step("dailyot.hoursWorked", hours),
        step("dailyot.dailyOvertime", daily_ot, "dir-overtime"),
        step("dailyot.dailyDoubleTime", daily_dt, "dir-overtime"),
        step("dailyot.seventhDayOvertime", seventh_ot, "dir-overtime"),
        step("dailyot.seventhDayDoubleTime", seventh_dt, "dir-overtime"),
        step("dailyot.weeklyOvertime", weekly_ot, "dlse-55"),
        step("dailyot.regularHours", regular_hours),
        step("dailyot.overtimeHours", overtime_hours),
        step("dailyot.doubleTimeHours", double_hours),
        step("dailyot.overtimeRate", ot_rate, "dir-overtime"),
        step("dailyot.doubleTimeRate", dt_rate, "dir-overtime"),
        step("dailyot.regularPay", regular_pay),
        step("dailyot.overtimePay", ot_pay),
        step("dailyot.doubleTimePay", dt_pay),
        step("dailyot.weeklyPay", weekly),
        step("dailyot.federalPay", federal, "dol-overtime"),
    ]
    return {
        "hoursWorked": float(hours), "seventhDay": seventh, "days": per_day,
        "regularHours": float(regular_hours), "overtimeHours": float(overtime_hours),
        "doubleTimeHours": float(double_hours), "weeklyOvertimeHours": float(weekly_ot),
        "overtimeRate": float(round(ot_rate, 6)), "doubleTimeRate": float(round(dt_rate, 6)),
        "regularPay": float(regular_pay), "overtimePay": float(ot_pay), "doubleTimePay": float(dt_pay),
        "weeklyPay": float(weekly), "federalPay": float(federal), "stateExtra": float(weekly - federal),
        "trace": trace,
    }


def case(rate, *days):
    return {"rate": rate, "days": list(days)}


CASES = [
    ("DLSE Manual 48.1.2.1: a 16-hour workday", case("20", "", "", "16", "", "", "", "")),
    ("DLSE Manual 48.1.3.2: five 8-hour days starting mid-week", case("20", "", "", "8", "8", "8", "8", "8")),
    ("DIR FAQ: Monday to Thursday and Saturday, 8 hours each", case("20", "", "8", "8", "8", "8", "", "8")),
    ("DLSE Form 55: $10 an hour, a 13-hour day", case("10", "13", "", "", "", "", "", "")),
    ("Four 10-hour days", case("25", "10", "10", "10", "10", "", "", "")),
    ("Five 10-hour days", case("25", "10", "10", "10", "10", "10", "", "")),
    ("Six 8-hour days (weekly overtime only)", case("22.50", "8", "8", "8", "8", "8", "8", "")),
    ("Seven 8-hour days (seventh-day premium)", case("22.50", "8", "8", "8", "8", "8", "8", "8")),
    ("Seven 10-hour days", case("30", "10", "10", "10", "10", "10", "10", "10")),
    ("Six days, one of them 14 hours", case("19.75", "8", "8", "14", "8", "8", "6", "")),
    ("Six 9-hour days", case("21", "9", "9", "9", "9", "9", "9", "")),
    ("Quarter hours: 8.5, 9.25, 12.75 and 7.5", case("24.37", "8.5", "9.25", "12.75", "7.5", "", "", "")),
    ("Seven days with a 0 in the middle (no seventh day)", case("20", "8", "8", "8", "0", "8", "8", "8")),
    ("A day entered over 24 hours counts as 24", case("20", "30", "", "", "", "", "", "")),
    ("Negative and non-numeric hours count as zero", case("20", "-4", "abc", "10", "", "", "", "")),
    ("Blank rate", case("", "10", "10", "", "", "", "", "")),
    ("Nothing entered", case("", "", "", "", "", "", "", "")),
]

GOLDEN = {  # from the sources' own worked examples
    "DLSE Manual 48.1.2.1: a 16-hour workday": {"regularHours": 8, "overtimeHours": 4, "doubleTimeHours": 4},
    "DLSE Manual 48.1.3.2: five 8-hour days starting mid-week": {"regularHours": 40, "overtimeHours": 0, "doubleTimeHours": 0},
    "DIR FAQ: Monday to Thursday and Saturday, 8 hours each": {"hoursWorked": 40, "overtimeHours": 0},
    "DLSE Form 55: $10 an hour, a 13-hour day": {"overtimeRate": 15, "doubleTimeRate": 20},
}


def main():
    out = []
    for name, c in CASES:
        e = expected(c)
        for key, want in GOLDEN.get(name, {}).items():
            assert F(str(e[key])) == want, f"{name}: {key} {e[key]}, the source says {want}"
        assert e["regularPay"] + e["overtimePay"] + e["doubleTimePay"] == e["weeklyPay"] or abs(
            e["regularPay"] + e["overtimePay"] + e["doubleTimePay"] - e["weeklyPay"]) < 1e-9, name
        assert e["stateExtra"] >= 0, name
        out.append({"name": name, "input": c, "expected": e})
    print(json.dumps({"tolerance": 0.005, "cases": out}, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
