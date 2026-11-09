"""Independent reference for data/test-vectors/state-overtime.json (the Alaska, Nevada and Colorado overtime calculators).

Written from each state's own publications, not from the C# or JS code or from data/tax/2026/. Exact fractions.

Alaska (AS 23.10.060; Summary of Alaska Wage and Hour Act; 8 AAC 15.910):
- Time and one-half for hours over 8 in a workday and over 40 in a week; "in determining whether an employee has worked
  more than 40 hours a week, the number of hours worked shall be determined without including hours that are worked in
  excess of eight hours in a day". A workday is 24 consecutive hours, a workweek seven of them.
- Doesn't apply to employers with fewer than four employees (left to the page; not modeled).

Nevada (NRS 608.018, 608.0123, 608.0126; Labor Commissioner's 2026 daily overtime bulletin; AO-2025-05):
- Time and one-half over 40 hours in a week of work, and over 8 hours in a workday only for an employee paid less than
  1 1/2 times the minimum wage: $18.00 an hour from July 1, 2026 ($12.00 minimum wage).
- AO-2025-05: daily and weekly overtime don't add together; the employee is owed whichever is more. Its two
  scenarios (44 hours each) owe 10 hours (daily wins) and 4 hours (weekly wins).

Colorado (COMPS Order #40, 7 CCR 1103-1, Rules 1.12, 1.13 and 4.1):
- Time and one-half for work over 40 hours per workweek, 12 hours per workday, or 12 consecutive hours; "whichever of
  the three calculations ... results in the greater payment of wages shall apply". Consecutive hours across two
  workdays aren't modeled (the calculator takes hours per workday).

All three: no double time and no seventh-day rule. For one workweek of daily hours (each capped at 24):
- Daily overtime = hours over the daily limit, added up over the days (none in Nevada at or above $18.00 an hour).
- Overtime hours = the greater of daily overtime and hours over 40 for the week; the weekly part shown is what the
  weekly rule adds on top of daily overtime. Regular hours = the rest.
- Overtime rate = rate x 1.5, not rounded. Pay for the week = rate x regular + overtime rate x overtime hours, to the
  cent; overtime pay to the cent; regular pay = the week minus overtime pay.
- Federal pay (for comparison) = rate x hours up to 40 + rate x 1.5 x hours over 40, to the cent.
- Blank, negative or non-numeric entries count as zero.

main() checks AO-2025-05's two scenarios: 10 and 4 hours of overtime.

Run: python tools/test-vectors/state_overtime.py > data/test-vectors/state-overtime.json
"""
import json
from fractions import Fraction as F

MULTIPLIER = F(3, 2)
WEEKLY_HOURS = 40
DAY_HOURS, WEEK_DAYS = 24, 7
FEDERAL_AFTER, FEDERAL_MULTIPLIER = 40, F(3, 2)  # DOL, Overtime Pay

RULES = {
    "AK": {"daily": 8, "below_rate": None, "source": "ak-wh-summary", "weekly_source": "ak-23-10-060"},
    "NV": {"daily": 8, "below_rate": F("18.00"), "source": "nrs-608", "weekly_source": "nv-ao-2025-05"},
    "CO": {"daily": 12, "below_rate": None, "source": "co-comps-40", "weekly_source": "co-comps-40"},
}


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
    rule = RULES[c["state"]]
    rate = num(c.get("rate"))
    typed = c.get("days", [])
    days = [min(num(typed[i]) if i < len(typed) else F(0), F(DAY_HOURS)) for i in range(WEEK_DAYS)]
    applies = rule["below_rate"] is None or rate < rule["below_rate"]
    limit = rule["daily"]
    per_day = []
    for h in days:
        ot = max(F(0), h - limit) if applies else F(0)
        per_day.append({"regular": float(h - ot), "overtime": float(ot), "doubleTime": 0.0})
    hours = sum(days, F(0))
    daily = sum((F(d["overtime"]) for d in per_day), F(0))
    overtime = max(daily, hours - WEEKLY_HOURS)
    weekly_part = overtime - daily
    regular = hours - overtime
    ot_rate = rate * MULTIPLIER
    week = half_up(rate * regular + ot_rate * overtime, 2)
    ot_pay = half_up(ot_rate * overtime, 2)
    regular_pay = week - ot_pay
    federal = half_up(rate * min(hours, FEDERAL_AFTER) + rate * FEDERAL_MULTIPLIER * max(F(0), hours - FEDERAL_AFTER), 2)
    trace = [
        step("dayot.hoursWorked", hours),
        step("dayot.dailyOvertime", daily, rule["source"]),
        step("dayot.weeklyOvertime", weekly_part, rule["weekly_source"]),
        step("dayot.regularHours", regular),
        step("dayot.overtimeHours", overtime),
        step("dayot.overtimeRate", ot_rate, rule["source"]),
        step("dayot.regularPay", regular_pay),
        step("dayot.overtimePay", ot_pay),
        step("dayot.weeklyPay", week),
        step("dayot.federalPay", federal, "dol-overtime"),
    ]
    return {
        "hoursWorked": float(hours), "seventhDay": False, "dailyOvertimeApplies": applies, "days": per_day,
        "regularHours": float(regular), "overtimeHours": float(overtime), "doubleTimeHours": 0.0,
        "weeklyOvertimeHours": float(weekly_part),
        "overtimeRate": float(round(ot_rate, 6)), "doubleTimeRate": 0.0,
        "regularPay": float(regular_pay), "overtimePay": float(ot_pay), "doubleTimePay": 0.0,
        "weeklyPay": float(week), "federalPay": float(federal), "stateExtra": float(week - federal),
        "trace": trace,
    }


def case(state, rate, *days):
    return {"state": state, "rate": rate, "days": list(days) + [""] * (WEEK_DAYS - len(days))}


SCENARIO_1 = ("10", "4", "12", "12", "6")  # AO-2025-05, Monday to Friday
SCENARIO_2 = ("9", "8", "9", "4", "8", "6")  # Monday to Saturday

CASES = [
    ("Alaska: four 10-hour days at $20", case("AK", "20", "", "10", "10", "10", "10")),
    ("Alaska: five 10-hour days at $20", case("AK", "20", "", "10", "10", "10", "10", "10")),
    ("Alaska: six 9-hour days at $24.50", case("AK", "24.50", "", "9", "9", "9", "9", "9", "9")),
    ("Alaska: five 8-hour days, no overtime", case("AK", "22", "", "8", "8", "8", "8", "8")),
    ("Alaska: seven 8-hour days (no seventh-day rule)", case("AK", "18", "8", "8", "8", "8", "8", "8", "8")),
    ("Alaska: a 30-hour entry counts as 24", case("AK", "20", "", "30")),
    ("Nevada AO-2025-05 scenario 1 at $15", case("NV", "15", "", *SCENARIO_1)),
    ("Nevada AO-2025-05 scenario 2 at $15", case("NV", "15", "", *SCENARIO_2)),
    ("Nevada: scenario 1 at $17.99, daily overtime applies", case("NV", "17.99", "", *SCENARIO_1)),
    ("Nevada: scenario 1 at $18.00, weekly overtime only", case("NV", "18.00", "", *SCENARIO_1)),
    ("Nevada: four 10-hour days at $16.50", case("NV", "16.50", "", "10", "10", "10", "10")),
    ("Nevada: four 10-hour days at $20, weekly overtime only", case("NV", "20", "", "10", "10", "10", "10")),
    ("Colorado: four 13-hour days at $22", case("CO", "22", "", "13", "13", "13", "13")),
    ("Colorado: three 14-hour days at $25", case("CO", "25", "", "14", "14", "14")),
    ("Colorado: five 10-hour days at $21.75", case("CO", "21.75", "", "10", "10", "10", "10", "10")),
    ("Colorado: one 12-hour day, no overtime", case("CO", "30", "", "12")),
    ("Colorado: quarter hours at $19.37", case("CO", "19.37", "", "12.25", "13.5", "8.75", "11", "9.5")),
    ("Nothing entered (Alaska)", case("AK", "")),
    ("Negative and non-numeric entries count as zero (Nevada)", case("NV", "abc", "-4", "10", "x", "9")),
]

GOLDEN = {  # AO-2025-05's own answers
    "Nevada AO-2025-05 scenario 1 at $15": {"overtimeHours": 10},
    "Nevada AO-2025-05 scenario 2 at $15": {"overtimeHours": 4},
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
