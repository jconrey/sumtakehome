"""Independent reference for data/test-vectors/overtime-deduction.json (the no-tax-on-overtime calculator).

Written from the publications, not from the C# or JS code or from data/tax/: the tables below are a separate
transcription, so a typo in a data file makes the tests fail. Exact fractions.

The deduction (26 U.S.C. 225; 2025 Schedule 1-A, Part III, lines 14-21):
- Qualified overtime compensation is overtime pay required by section 7 of the Fair Labor Standards Act in excess of
  the regular rate (225(c)(1)). The FLSA requires time and one-half (DOL "Overtime Pay"), so for hourly pay the
  qualified part is rate x 1/2 x overtime hours, whatever multiple the employer actually pays. The calculator takes
  either that amount as known (from a W-2 or pay stub) or an hourly rate, overtime hours a week and weeks.
- Line 15: the smaller of it or $12,500 ($25,000 married filing jointly) (225(b)(1)).
- Lines 16-20: MAGI over $150,000 ($300,000 married filing jointly), divided by $1,000 and rounded down to a whole
  number, x $100 (225(b)(2)). Line 21: line 15 minus that, not below zero.
- Married filing separately gets none (225(e); "If married, you must file jointly").
- 2025 and 2026 use the same amounts: the statute fixes them, and neither revenue procedure adjusts them.

The tax it saves, as an estimate: taxable income = MAGI - the standard deduction for the year and status (MAGI stands
in for AGI; no other deductions), through the year's tax rate table (Rev. Proc. 2024-40 section 2.01 for 2025,
Rev. Proc. 2025-32 section 4.01 for 2026), with and without the deduction. Standard deductions: 2025 from Rev. Proc.
2025-32 section 3.01 (as amended by the OBBBA), 2026 from Rev. Proc. 2025-32 section 4.14(1). The saving is rounded to
the cent; the taxes are not rounded until then. Blank, negative or non-numeric entries count as zero.

main() checks each table: the tax stated for each row must equal the previous row's tax plus its rate over the band.

Run: python tools/test-vectors/overtime_deduction.py > data/test-vectors/overtime-deduction.json
"""
import json
from fractions import Fraction as F

STATUSES = ("single", "married", "headOfHousehold", "marriedSeparately")
FLSA_PREMIUM = F(1, 2)  # time and one-half: the half over the regular rate (DOL "Overtime Pay"; 26 U.S.C. 225(c)(1))
CAP = {"single": 12500, "married": 25000, "headOfHousehold": 12500}  # 225(b)(1); Schedule 1-A line 15
PHASE_START = {"single": 150000, "married": 300000, "headOfHousehold": 150000}  # 225(b)(2); line 17
STEP, REDUCTION = 1000, 100  # lines 19-20
DEDUCTION_SOURCE = {2025: "sch1a-2025", 2026: "irc-225"}
RATES_SOURCE = {2025: "rp-24-40", 2026: "rp-25-32"}

# (over, tax at "over", rate %), as each table's rows state them.
TABLES = {
    2025: {  # Rev. Proc. 2024-40, section 2.01, Tables 1-4
        "married": [(0, "0", 10), (23850, "2385", 12), (96950, "11157", 22), (206700, "35302", 24),
                    (394600, "80398", 32), (501050, "114462", 35), (751600, "202154.50", 37)],
        "headOfHousehold": [(0, "0", 10), (17000, "1700", 12), (64850, "7442", 22), (103350, "15912", 24),
                            (197300, "38460", 32), (250500, "55484", 35), (626350, "187031.50", 37)],
        "single": [(0, "0", 10), (11925, "1192.50", 12), (48475, "5578.50", 22), (103350, "17651", 24),
                   (197300, "40199", 32), (250525, "57231", 35), (626350, "188769.75", 37)],
        "marriedSeparately": [(0, "0", 10), (11925, "1192.50", 12), (48475, "5578.50", 22), (103350, "17651", 24),
                              (197300, "40199", 32), (250525, "57231", 35), (375800, "101077.25", 37)],
    },
    2026: {  # Rev. Proc. 2025-32, section 4.01, Tables 1-4
        "married": [(0, "0", 10), (24800, "2480", 12), (100800, "11600", 22), (211400, "35932", 24),
                    (403550, "82048", 32), (512450, "116896", 35), (768700, "206583.50", 37)],
        "headOfHousehold": [(0, "0", 10), (17700, "1770", 12), (67450, "7740", 22), (105700, "16155", 24),
                            (201750, "39207", 32), (256200, "56631", 35), (640600, "191171", 37)],
        "single": [(0, "0", 10), (12400, "1240", 12), (50400, "5800", 22), (105700, "17966", 24),
                   (201775, "41024", 32), (256225, "58448", 35), (640600, "192979.25", 37)],
        "marriedSeparately": [(0, "0", 10), (12400, "1240", 12), (50400, "5800", 22), (105700, "17966", 24),
                              (201775, "41024", 32), (256225, "58448", 35), (384350, "103291.75", 37)],
    },
}
STANDARD = {
    2025: {"married": 31500, "headOfHousehold": 23625, "single": 15750, "marriedSeparately": 15750},  # RP 2025-32 3.01
    2026: {"married": 32200, "headOfHousehold": 24150, "single": 16100, "marriedSeparately": 16100},  # RP 2025-32 4.14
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


def row(year, status, taxable):
    over, base, pct = [r for r in TABLES[year][status] if taxable >= r[0]][-1]
    return F(over), F(base), F(pct, 100)


def tax(year, status, taxable):
    over, base, rate = row(year, status, taxable)
    return base + rate * (taxable - over)


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def expected(c):
    year = c["year"] if c.get("year") in TABLES else 2026
    status = c["status"] if c.get("status") in STATUSES else "single"
    if c.get("known") is not None:
        qualified = half_up(num(c["known"]), 2)
    else:
        qualified = half_up(num(c.get("rate")) * FLSA_PREMIUM * num(c.get("hours")) * num(c.get("weeks")), 2)
    magi = num(c.get("magi"))
    eligible = status != "marriedSeparately"
    ds = DEDUCTION_SOURCE[year]
    trace = [step("otd.qualified", qualified, "irc-225")]
    if eligible:
        cap = F(CAP[status])
        limited = min(qualified, cap)
        start = F(PHASE_START[status])
        steps = max(0, int((magi - start) // STEP)) if magi > start else 0
        reduction = F(steps * REDUCTION)
        deduction = max(F(0), limited - reduction)
        trace += [step("otd.cap", cap, ds), step("otd.limited", limited, ds), step("otd.magi", magi),
                  step("otd.phaseOutStart", start, ds), step("otd.reduction", reduction, ds),
                  step("otd.deduction", deduction, ds)]
    else:
        cap = limited = reduction = deduction = F(0)
        trace += [step("otd.magi", magi), step("otd.deduction", deduction, ds)]
    standard = F(STANDARD[year][status])
    before = max(F(0), magi - standard)
    after = max(F(0), before - deduction)
    tax_before, tax_after = tax(year, status, before), tax(year, status, after)
    saved = half_up(tax_before - tax_after, 2)
    rs = RATES_SOURCE[year]
    trace += [step("otd.standardDeduction", standard, "rp-25-32"), step("otd.taxableBefore", before),
              step("otd.taxBefore", tax_before, rs), step("otd.taxableAfter", after), step("otd.taxAfter", tax_after, rs),
              step("otd.taxSaved", saved)]
    return {
        "year": year, "status": status, "eligible": eligible,
        "qualified": float(qualified), "cap": float(cap), "limited": float(limited), "reduction": float(reduction),
        "deduction": float(deduction), "standardDeduction": float(standard),
        "taxableBefore": float(before), "taxableAfter": float(after),
        "taxBefore": float(round(tax_before, 6)), "taxAfter": float(round(tax_after, 6)), "taxSaved": float(saved),
        "marginalRate": float(row(year, status, before)[2]),
        "trace": trace,
    }


def known(year, status, amount, magi):
    return {"year": year, "status": status, "known": amount, "magi": magi}


def hourly(year, status, rate, hours, weeks, magi):
    return {"year": year, "status": status, "rate": rate, "hours": hours, "weeks": weeks, "magi": magi}


CASES = [
    ("2026 single, $25/hour, 5 overtime hours a week for 52 weeks, $70,000", hourly(2026, "single", "25", "5", "52", "70000")),
    ("2025 single, $25/hour, 5 overtime hours a week for 52 weeks, $70,000", hourly(2025, "single", "25", "5", "52", "70000")),
    ("2026 married, $32.50/hour, 8 overtime hours for 50 weeks, $140,000", hourly(2026, "married", "32.50", "8", "50", "140000")),
    ("2026 head of household, $19.75/hour, 6.5 overtime hours for 48 weeks, $55,000",
     hourly(2026, "headOfHousehold", "19.75", "6.5", "48", "55000")),
    ("2025 married, known $9,800, $96,000", known(2025, "married", "9800", "96000")),
    ("2026 single, known $20,000 (over the $12,500 cap), $95,000", known(2026, "single", "20000", "95000")),
    ("2026 married, known $30,000 (over the $25,000 cap), $250,000", known(2026, "married", "30000", "250000")),
    ("2026 single, known $8,000, MAGI $150,999 (no whole $1,000 over)", known(2026, "single", "8000", "150999")),
    ("2026 single, known $8,000, MAGI $151,000 (one $1,000 over)", known(2026, "single", "8000", "151000")),
    ("2026 single, known $12,500, MAGI $210,500 (60 steps)", known(2026, "single", "12500", "210500")),
    ("2026 single, known $12,500, MAGI $275,000 (fully phased out)", known(2026, "single", "12500", "275000")),
    ("2025 married, known $25,000, MAGI $312,345 (12 steps)", known(2025, "married", "25000", "312345")),
    ("2026 married filing separately (not eligible)", known(2026, "marriedSeparately", "6000", "80000")),
    ("2026 single, deduction crosses the 22%/12% line", known(2026, "single", "10000", "70000")),
    ("2026 single, income under the standard deduction (saves nothing)", known(2026, "single", "3000", "15000")),
    ("2025 head of household, $28/hour, 10 overtime hours for 26 weeks, $120,000",
     hourly(2025, "headOfHousehold", "28", "10", "26", "120000")),
    ("2026 single, blank and negative entries", {"year": 2026, "status": "single", "rate": "", "hours": "-5", "weeks": "52", "magi": "-1"}),
    ("unknown year and status count as 2026 single", {"year": 2030, "status": "widow", "known": "4000", "magi": "60000"}),
]


def check_tables():
    for year, by_status in TABLES.items():
        for status, rows in by_status.items():
            for (o0, b0, p0), (o1, b1, _) in zip(rows, rows[1:]):
                want = F(b0) + F(p0, 100) * (o1 - o0)
                assert F(b1) == want, f"{year} {status} row over {o1}: table says {b1}, bands give {want}"


def main():
    check_tables()
    out = {"tolerance": 0.005, "cases": [{"name": n, "input": c, "expected": expected(c)} for n, c in CASES]}
    print(json.dumps(out, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
