"""Independent reference for data/test-vectors/salary-to-hourly.json (the salary to hourly calculator).

Written from 29 CFR 778.113 and IRS Publication 15-T, not from the C# or JS code or from data/tax/2026/. Exact
fractions.

- 29 CFR 778.113(a): a weekly salary's regular hourly rate "is computed by dividing the salary by the number of hours
  which the salary is intended to compensate."
- 29 CFR 778.113(b): "A monthly salary is subject to translation to its equivalent weekly wage by multiplying by 12
  (the number of months) and dividing by 52 (the number of weeks). A semimonthly salary is translated into its
  equivalent weekly wage by multiplying by 24 and dividing by 52."
- Publication 15-T, Worksheet 1A, Table 3: 52 weekly, 26 biweekly, 24 semimonthly and 12 monthly pay periods a year.

The calculator takes one amount and what it covers (an hour, week, two weeks, half a month, month or year), hours per
week, and optional unpaid weeks off:

- Weeks worked = 52 - unpaid weeks (unpaid weeks between 0 and 52). Hours a year = hours per week x weeks worked.
- An hourly rate: yearly pay = rate x hours a year.
- Any other amount: yearly pay = amount x its payments a year (1, 12, 24, 26 or 52); hourly rate = yearly pay / hours a
  year, none with no hours. With no unpaid weeks this is the regulation's method exactly: amount x payments / 52 is
  the weekly equivalent, divided by the hours per week.
- Weekly, biweekly, semimonthly and monthly pay = yearly pay / 52, 26, 24 and 12; pay for a week worked = yearly pay /
  weeks worked (none with no weeks worked).
- Only the outputs are rounded, each to the cent, half up, from the unrounded yearly pay (the regulation's own example
  gives $375 / 40 as $9.38).
- Blank, negative or non-numeric entries count as zero; an unknown period is a year.

The trace ("Show the math") lists every step as {id, amount, source}, like the other calculators'; the pay for a week
worked is listed only when there are unpaid weeks.

main() checks the regulation's worked examples to the cent:
- 778.113(a): $350 a week for 35 hours is $10 an hour; $375 for a 40-hour week is $9.38.
- 778.113(b): a monthly salary of $1,560, or a semimonthly salary of $780, for 40 hours a week is $9 an hour.

Run: python tools/test-vectors/salary_to_hourly.py > data/test-vectors/salary-to-hourly.json
"""
import json
from fractions import Fraction as F

WEEKS = 52  # 778.113(b) "52 (the number of weeks)"; Pub 15-T weekly pay periods
PAYMENTS = {  # payments a year: 778.113(b) for month (12) and semimonthly (24); Pub 15-T Table 3 for all
    "week": 52,
    "biweekly": 26,
    "semimonthly": 24,
    "month": 12,
    "year": 1,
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
    per = c.get("per") if c.get("per") in ("hour", *PAYMENTS) else "year"
    amount = num(c.get("amount"))
    hours = num(c.get("hoursPerWeek"))
    unpaid = min(num(c.get("unpaidWeeks")), F(WEEKS))
    weeks_worked = WEEKS - unpaid
    hours_year = hours * weeks_worked
    if per == "hour":
        yearly_exact = amount * hours_year
        hourly_exact = amount
    else:
        yearly_exact = amount * PAYMENTS[per]
        hourly_exact = yearly_exact / hours_year if hours_year > 0 else None
    hourly = None if hourly_exact is None else half_up(hourly_exact, 2)
    weekly = half_up(yearly_exact / WEEKS, 2)
    biweekly = half_up(yearly_exact / 26, 2)
    semimonthly = half_up(yearly_exact / 24, 2)
    monthly = half_up(yearly_exact / 12, 2)
    yearly = half_up(yearly_exact, 2)
    worked_week = half_up(yearly_exact / weeks_worked, 2) if weeks_worked > 0 else F(0)
    trace = [
        step("salaryhourly.hoursPerYear", hours_year, "p15t"),
        step("salaryhourly.yearlyPay", yearly),
        step("salaryhourly.hourlyRate", hourly or 0, "cfr-778-113"),
        step("salaryhourly.weeklyPay", weekly, "p15t"),
        step("salaryhourly.biweeklyPay", biweekly, "p15t"),
        step("salaryhourly.semimonthlyPay", semimonthly, "p15t"),
        step("salaryhourly.monthlyPay", monthly, "p15t"),
    ]
    if unpaid > 0:
        trace.append(step("salaryhourly.workedWeekPay", worked_week))
    return {
        "amount": float(amount), "per": per, "hoursPerWeek": float(hours), "unpaidWeeks": float(unpaid),
        "weeksWorked": float(weeks_worked), "hoursPerYear": float(hours_year),
        "hourlyRate": None if hourly is None else float(hourly),
        "weeklyPay": float(weekly), "biweeklyPay": float(biweekly), "semimonthlyPay": float(semimonthly),
        "monthlyPay": float(monthly), "yearlyPay": float(yearly), "workedWeekPay": float(worked_week),
        "trace": trace,
    }


def case(amount, per, hours="40", unpaid=""):
    return {"amount": amount, "per": per, "hoursPerWeek": hours, "unpaidWeeks": unpaid}


CASES = [
    ("778.113(a): $350 a week for 35 hours", case("350", "week", "35")),
    ("778.113(a): $375 for a 40-hour week", case("375", "week", "40")),
    ("778.113(b): $1,560 a month for 40 hours a week", case("1560", "month", "40")),
    ("778.113(b): $780 twice a month for 40 hours a week", case("780", "semimonthly", "40")),
    ("$60,000 a year, 40 hours a week", case("60000", "year")),
    ("$25 an hour, 40 hours a week", case("25", "hour")),
    ("$52,000 a year, 37.5 hours a week", case("52000", "year", "37.5")),
    ("$18.50 an hour, 30 hours a week, 2 unpaid weeks", case("18.5", "hour", "30", "2")),
    ("$75,000 a year, 45 hours a week, 4 unpaid weeks", case("75000", "year", "45", "4")),
    ("$2,000 every two weeks, 40 hours a week", case("2000", "biweekly")),
    ("$4,333.33 a month, 40 hours a week", case("4333.33", "month")),
    ("$100,000 a year, 40 hours a week", case("100000", "year")),
    ("$15 an hour, 40 hours a week", case("15", "hour")),
    ("Salary with no hours", case("60000", "year", "")),
    ("Every week unpaid", case("25", "hour", "40", "60")),
    ("Nothing entered", case("", "year", "")),
    ("Unknown period counts as a year", case("50000", "decade")),
    ("Negative and non-numeric entries count as zero", case("-20", "hour", "abc", "-3")),
]

GOLDEN = {  # from the regulation's own worked examples
    "778.113(a): $350 a week for 35 hours": {"hourlyRate": 10},
    "778.113(a): $375 for a 40-hour week": {"hourlyRate": F("9.38")},
    "778.113(b): $1,560 a month for 40 hours a week": {"hourlyRate": 9},
    "778.113(b): $780 twice a month for 40 hours a week": {"hourlyRate": 9},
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
