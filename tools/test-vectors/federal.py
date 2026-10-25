"""Independent reference for data/test-vectors/federal.json (the federal paycheck engine).

Written from the 2026 IRS publications, not from the C# or JS code or from data/tax/2026.json: the tables below are
a separate transcription of Pub 15-T (2026), so a typo in the data file makes the tests fail. Exact fractions.

W-2 (employee): federal income tax withholding by Pub 15-T Worksheet 1A with a 2020-or-later Form W-4 and no
adjustments (Step 2 not checked, nothing in Steps 3-4), rounded to the nearest dollar (halves up); Social Security
6.2% and Medicare 1.45% of the paycheck (Pub 15), each rounded to the cent. No year-to-date: notes flag yearly pay
over the Social Security wage base ($184,500) or the Additional Medicare threshold ($200,000).
1099 (contractor): nothing withheld. Self-employment tax on 92.35% of yearly net (12.4% up to the wage base, 2.9%
on all; IRS Topic 554), plus an income tax estimate on yearly net minus half the SE tax, through the same 2026
schedules; per pay period and rounded to the cent. No QBI deduction, no Additional Medicare.

The IRS wage-bracket table (Pub 15-T 2026, weekly, Forms W-4 2020 or later, standard withholding) is the outside
check: at the middle of each bracket the percentage method must give the table's amount. main() asserts it.
Run: python tools/test-vectors/federal.py > data/test-vectors/federal.json
"""
import json
from fractions import Fraction as F

PERIODS = {"weekly": 52, "biweekly": 26, "semimonthly": 24, "monthly": 12}
LINE_1G = {"single": 8600, "married": 12900, "headOfHousehold": 8600}
# Pub 15-T 2026, Annual Percentage Method, STANDARD schedules: (at least, tentative amount, percent over "at least").
TABLES = {
    "single": [(0, "0", 0), (7500, "0", 10), (19900, "1240", 12), (57900, "5800", 22), (113200, "17966", 24),
               (209275, "41024", 32), (263725, "58448", 35), (648100, "192979.25", 37)],
    "married": [(0, "0", 0), (19300, "0", 10), (44100, "2480", 12), (120100, "11600", 22), (230700, "35932", 24),
                (422850, "82048", 32), (531750, "116896", 35), (788000, "206583.50", 37)],
    "headOfHousehold": [(0, "0", 0), (15550, "0", 10), (33250, "1770", 12), (83000, "7740", 22), (121250, "16155", 24),
                        (217300, "39207", 32), (271750, "56631", 35), (656150, "191171", 37)],
}
SS_RATE, SS_BASE = F("0.062"), 184500
MEDICARE_RATE, ADDITIONAL_THRESHOLD = F("0.0145"), 200000
SE_FACTOR, SE_SS, SE_MEDICARE = F("0.9235"), F("0.124"), F("0.029")

# Pub 15-T 2026 weekly wage-bracket rows containing these wages (standard withholding, Forms W-4 2020 or later).
IRS_WEEKLY = {
    ("single", 600): 30, ("single", 700): 42, ("single", 1000): 78, ("single", 1200): 102,
    ("married", 600): 0, ("married", 700): 8, ("married", 1000): 38, ("married", 1200): 60,
    ("headOfHousehold", 600): 14, ("headOfHousehold", 700): 24, ("headOfHousehold", 1000): 57, ("headOfHousehold", 1200): 81,
}


def half_up(x, places=0):
    q = F(10) ** places
    return F(int(x * q + F(1, 2)), q) if x >= 0 else -half_up(-x, places)


def annual_table_tax(status, adjusted):
    at_least, tentative, pct = [row for row in TABLES[status] if adjusted >= row[0]][-1]
    return F(tentative) + F(pct, 100) * (adjusted - at_least)


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError):
        return F(0)
    return v if v > 0 else F(0)


def money(x):
    return None if x is None else float(x)


def expected(case):
    pay, periods, status = num(case["pay"]), PERIODS[case["frequency"]], case["status"]
    annual = pay * periods
    out = {k: None for k in ("incomeTax", "socialSecurity", "medicare", "totalTax", "takeHome", "centsPerDollar",
                             "selfEmploymentTax", "incomeTaxEstimate", "setAside", "setAsidePercent")}
    out["overWageBase"] = annual > SS_BASE
    out["overAdditionalMedicare"] = annual > ADDITIONAL_THRESHOLD
    if case["type"] == "w2":
        adjusted = max(F(0), annual - LINE_1G[status])
        income = half_up(annual_table_tax(status, adjusted) / periods)
        ss, med = half_up(pay * SS_RATE, 2), half_up(pay * MEDICARE_RATE, 2)
        total = income + ss + med
        out.update(incomeTax=money(income), socialSecurity=money(ss), medicare=money(med), totalTax=money(total),
                   takeHome=money(pay - total),
                   centsPerDollar=None if pay == 0 else int(half_up(total / pay * 100)))
    else:
        base = annual * SE_FACTOR
        se_annual = min(base, F(SS_BASE)) * SE_SS + base * SE_MEDICARE
        adjusted = max(F(0), annual - se_annual / 2 - LINE_1G[status])
        se = half_up(se_annual / periods, 2)
        income = half_up(annual_table_tax(status, adjusted) / periods, 2)
        aside = se + income
        out.update(selfEmploymentTax=money(se), incomeTaxEstimate=money(income), setAside=money(aside),
                   takeHome=money(pay - aside),
                   setAsidePercent=None if pay == 0 else float(round(aside / pay * 100, 6)))
    return out


def case(type_, pay, frequency="weekly", status="single"):
    return {"type": type_, "pay": pay, "frequency": frequency, "status": status}


CASES = [
    ("W-2 zero pay", case("w2", "0")),
    ("W-2 blank pay", case("w2", "")),
    ("W-2 $600 weekly single", case("w2", "600")),
    ("W-2 $700 weekly single", case("w2", "700")),
    ("W-2 $1,000 weekly single", case("w2", "1000")),
    ("W-2 $1,200 weekly single", case("w2", "1200")),
    ("W-2 $600 weekly married", case("w2", "600", status="married")),
    ("W-2 $700 weekly married", case("w2", "700", status="married")),
    ("W-2 $1,000 weekly married", case("w2", "1000", status="married")),
    ("W-2 $1,200 weekly married", case("w2", "1200", status="married")),
    ("W-2 $600 weekly head of household", case("w2", "600", status="headOfHousehold")),
    ("W-2 $700 weekly head of household", case("w2", "700", status="headOfHousehold")),
    ("W-2 $1,000 weekly head of household", case("w2", "1000", status="headOfHousehold")),
    ("W-2 $1,200 weekly head of household", case("w2", "1200", status="headOfHousehold")),
    ("W-2 $1,500 biweekly single", case("w2", "1500", "biweekly")),
    ("W-2 $2,500 semimonthly married", case("w2", "2500", "semimonthly", "married")),
    ("W-2 $5,000 monthly head of household", case("w2", "5000", "monthly", "headOfHousehold")),
    ("W-2 $4,000 weekly single (over both thresholds)", case("w2", "4000")),
    ("W-2 $60,000 monthly single (37% bracket)", case("w2", "60000", "monthly")),
    ("1099 $700 weekly single", case("1099", "700")),
    ("1099 $1,000 weekly married", case("1099", "1000", status="married")),
    ("1099 $300 weekly single (no income tax)", case("1099", "300")),
    ("1099 $5,000 weekly single (SE Social Security capped)", case("1099", "5000")),
    ("1099 zero pay", case("1099", "0")),
]


def main():
    # Outside check: the percentage method lands on the IRS weekly wage-bracket amounts.
    for (status, wage), irs in IRS_WEEKLY.items():
        got = expected(case("w2", str(wage), "weekly", status))["incomeTax"]
        assert got == irs, f"{status} ${wage}: percentage method {got}, IRS wage bracket {irs}"
    out = {"tolerance": 0.005, "cases": []}
    for name, c in CASES:
        out["cases"].append({"name": name, "input": c, "expected": expected(c)})
    print(json.dumps(out, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
