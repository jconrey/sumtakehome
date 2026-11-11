"""Independent reference for data/test-vectors/contractor-tax.json (the 1099 tax calculator).

Written from the 2026 IRS publications, not from the C# or JS code or from data/tax/2026/: the figures below are a
separate transcription, so a typo in a data file makes the tests fail. Exact fractions.

One person's 1099 (self-employment) income for 2026 and nothing else: no wages, no other income, the standard
deduction, no credits. The steps follow the 2026 Form 1040-ES Estimated Tax Worksheet and its Self-Employment Tax and
Deduction Worksheet (also Pub 505 (2026) Worksheets 2-1 and 2-3):
- Net profit (Schedule C line 31): 1099 income minus business expenses, not below zero (a loss is left out).
- Net earnings (SE worksheet line 3; Schedule SE line 4a): net profit x 92.35%. Under $400 there is no
  self-employment tax (Schedule SE (2026) line 4c: "If less than $400, stop; you don't owe self-employment tax.").
- Self-employment tax (lines 4-10): 2.9% of net earnings plus 12.4% of net earnings up to $184,500 (Form 1040-ES
  2026, "Social security tax ... $184,500"), rounded to the cent. Deduction (line 11): 50% of it, to the cent.
- AGI (Estimated Tax Worksheet line 1): net profit minus that deduction.
- Standard deduction (line 2a; Form 1040-ES 2026 What's New): $16,100 single or married filing separately, $32,200
  married filing jointly, $24,150 head of household.
- QBI deduction (line 2b): Form 8995 simplified computation when taxable income before it (AGI minus the standard
  deduction, not below zero) is at or below the threshold (Rev. Proc. 2025-32 section 4.26: $201,750; $403,500 married
  filing jointly; $201,775 married filing separately). QBI is net profit minus the deductible part of self-employment
  tax (Form 8995 instructions, "Determining Your Qualified Business Income"). Deduction = the smaller of 20% of QBI and
  20% of taxable income before it (Form 8995 lines 5, 14, 15), but not less than $400 when QBI is at least $1,000
  (26 U.S.C. 199A(i); Rev. Proc. 2025-32 section 2.12), to the cent. Above the threshold Form 8995-A applies, which
  this reference (like the calculator) doesn't model: the deduction is left at zero and flagged.
- Taxable income (line 3) through the 2026 Tax Rate Schedules printed in Form 1040-ES (line 4), to the cent.
- Additional Medicare Tax (line 10, other taxes): 0.9% of self-employment income (Schedule SE line 6, zero when under
  $400) over $200,000 ($250,000 married filing jointly, $125,000 married filing separately) (Pub 505 (2026), chapter
  2, Step 4), to the cent.
- Total tax (line 11c) = income tax + self-employment tax + Additional Medicare Tax. Quarterly payment: one-fourth of
  it, to the cent ("in four equal amounts", Form 1040-ES Payment Due Dates). 90% of it (line 12a), to the cent.
  Estimated payments are required when the total is $1,000 or more (General Rule 1).
- Share of the 1099 income to set aside: total tax / 1099 income x 100 (None with no income). Left after tax: net
  profit minus total tax.
Blank, negative or non-numeric entries count as zero; an unknown filing status counts as single.

main() checks each rate schedule (each row's tax equals the row before plus its rate over the band) and Pub 505's
quarterly example ($1,800 of estimated tax is four payments of $450).

Run: python tools/test-vectors/contractor_tax.py > data/test-vectors/contractor-tax.json
"""
import json
from fractions import Fraction as F

STATUSES = ("single", "married", "headOfHousehold", "marriedSeparately")
SE_FACTOR, SE_MEDICARE, SE_SS = F("0.9235"), F("0.029"), F("0.124")  # 1040-ES SE worksheet lines 3, 4, 9
SS_MAX = 184500  # 1040-ES SE worksheet line 5
SE_MINIMUM = 400  # Schedule SE line 4c
SE_DEDUCTIBLE = F(1, 2)  # SE worksheet line 11
STANDARD = {"single": 16100, "married": 32200, "headOfHousehold": 24150, "marriedSeparately": 16100}
QBI_RATE, QBI_LIMIT_RATE = F(20, 100), F(20, 100)  # Form 8995 lines 5 and 14
QBI_THRESHOLD = {"single": 201750, "married": 403500, "headOfHousehold": 201750, "marriedSeparately": 201775}
QBI_MIN_DEDUCTION, QBI_MIN_INCOME = 400, 1000  # 199A(i)
ADDITIONAL_RATE = F("0.009")
ADDITIONAL_THRESHOLD = {"single": 200000, "married": 250000, "headOfHousehold": 200000, "marriedSeparately": 125000}
INSTALLMENTS, CURRENT_YEAR_SHARE, REQUIRED_AT = 4, F(90, 100), 1000
# Form 1040-ES (2026), 2026 Tax Rate Schedules X, Y-1, Z and Y-2: (over, tax at "over", rate %).
SCHEDULES = {
    "single": [(0, "0", 10), (12400, "1240", 12), (50400, "5800", 22), (105700, "17966", 24), (201775, "41024", 32),
               (256225, "58448", 35), (640600, "192979.25", 37)],
    "married": [(0, "0", 10), (24800, "2480", 12), (100800, "11600", 22), (211400, "35932", 24), (403550, "82048", 32),
                (512450, "116896", 35), (768700, "206583.50", 37)],
    "headOfHousehold": [(0, "0", 10), (17700, "1770", 12), (67450, "7740", 22), (105700, "16155", 24),
                        (201750, "39207", 32), (256200, "56631", 35), (640600, "191171", 37)],
    "marriedSeparately": [(0, "0", 10), (12400, "1240", 12), (50400, "5800", 22), (105700, "17966", 24),
                          (201775, "41024", 32), (256225, "58448", 35), (384350, "103291.75", 37)],
}


def half_up(x, places=0):
    q = F(10) ** places
    return F(int(x * q + F(1, 2)), q) if x >= 0 else -half_up(-x, places)


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError, ZeroDivisionError):
        return F(0)
    return v if v > 0 else F(0)


def row(status, taxable):
    over, base, pct = [r for r in SCHEDULES[status] if taxable >= r[0]][-1]
    return F(over), F(base), F(pct, 100)


def tax(status, taxable):
    over, base, rate = row(status, taxable)
    return base + rate * (taxable - over)


def quarter(total):
    return half_up(total / INSTALLMENTS, 2)


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def expected(c):
    status = c["status"] if c.get("status") in STATUSES else "single"
    income, expenses = num(c.get("income")), num(c.get("expenses"))
    net = max(F(0), income - expenses)
    earnings = net * SE_FACTOR
    owes = earnings >= SE_MINIMUM
    ss = min(earnings, F(SS_MAX)) * SE_SS if owes else F(0)
    med = earnings * SE_MEDICARE if owes else F(0)
    se = half_up(ss + med, 2)
    deduction = half_up(se * SE_DEDUCTIBLE, 2)
    agi = net - deduction
    standard = F(STANDARD[status])
    before = max(F(0), agi - standard)
    qbi = max(F(0), net - deduction)
    qbi_estimated = before <= QBI_THRESHOLD[status]
    if qbi_estimated:
        regular = min(qbi * QBI_RATE, before * QBI_LIMIT_RATE)
        qbi_deduction = half_up(max(regular, F(QBI_MIN_DEDUCTION) if qbi >= QBI_MIN_INCOME else F(0)), 2)
    else:
        qbi_deduction = F(0)
    taxable = max(F(0), before - qbi_deduction)
    income_tax = half_up(tax(status, taxable), 2)
    se_income = earnings if owes else F(0)
    additional = half_up(ADDITIONAL_RATE * max(F(0), se_income - ADDITIONAL_THRESHOLD[status]), 2)
    total = income_tax + se + additional
    quarterly = quarter(total)
    trace = [
        step("c1099.income", income), step("c1099.expenses", expenses), step("c1099.netProfit", net),
        step("c1099.netEarnings", earnings, "tc554"), step("c1099.seSocialSecurity", ss, "tc554"),
        step("c1099.seMedicare", med, "tc554"), step("c1099.seTax", se, "sch-se-2026"),
        step("c1099.seDeduction", deduction, "tc554"), step("c1099.agi", agi),
        step("c1099.standardDeduction", standard, "rp-25-32"), step("c1099.taxableBeforeQbi", before),
        step("c1099.qbi", qbi, "i8995"), step("c1099.qbiDeduction", qbi_deduction, "f8995"),
        step("c1099.taxableIncome", taxable), step("c1099.incomeTax", income_tax, "rp-25-32"),
        step("c1099.additionalMedicare", additional, "p505-2026"), step("c1099.totalTax", total),
        step("c1099.quarterly", quarterly, "f1040es-2026"),
    ]
    return {
        "status": status, "income": float(income), "expenses": float(expenses), "netProfit": float(net),
        "netEarnings": float(round(earnings, 6)), "owesSelfEmploymentTax": owes,
        "seSocialSecurity": float(round(ss, 6)), "seMedicare": float(round(med, 6)),
        "selfEmploymentTax": float(se), "seDeduction": float(deduction), "agi": float(agi),
        "standardDeduction": float(standard), "taxableBeforeQbi": float(before), "qbi": float(qbi),
        "qbiEstimated": qbi_estimated, "qbiDeduction": float(qbi_deduction), "taxableIncome": float(taxable),
        "incomeTax": float(income_tax), "marginalRate": float(row(status, taxable)[2]),
        "additionalMedicareTax": float(additional), "totalTax": float(total), "quarterly": float(quarterly),
        "currentYearSafeHarbor": float(half_up(total * CURRENT_YEAR_SHARE, 2)),
        "estimatedPaymentsRequired": total >= REQUIRED_AT,
        "setAsidePercent": None if income == 0 else float(round(total / income * 100, 6)),
        "leftAfterTax": float(net - total),
        "trace": trace,
    }


def case(status, income, expenses="0"):
    return {"status": status, "income": income, "expenses": expenses}


CASES = [
    ("single, $60,000 of 1099 income, $5,000 of expenses", case("single", "60000", "5000")),
    ("married filing jointly, $80,000, no expenses", case("married", "80000")),
    ("head of household, $45,000, $3,000 of expenses", case("headOfHousehold", "45000", "3000")),
    ("married filing separately, $120,000, $10,000 of expenses", case("marriedSeparately", "120000", "10000")),
    ("single, $35,000.50, $1,234.56 of expenses (cents)", case("single", "35000.50", "1234.56")),
    ("single, $430 (net earnings under $400: no self-employment tax)", case("single", "430")),
    ("single, $434 (net earnings just over $400)", case("single", "434")),
    ("single, $1,000 less $100 of expenses (QBI under $1,000: no minimum deduction)", case("single", "1000", "100")),
    ("single, $3,000 (QBI minimum deduction of $400)", case("single", "3000")),
    ("single, $230,000 (Social Security part capped; QBI just under the threshold)", case("single", "230000")),
    ("single, $250,000 (over the QBI threshold; Additional Medicare Tax)", case("single", "250000")),
    ("married filing jointly, $300,000 (Additional Medicare Tax over $250,000)", case("married", "300000")),
    ("married filing separately, $150,000 (Additional Medicare Tax over $125,000)", case("marriedSeparately", "150000")),
    ("head of household, $1,000,000 (37% bracket)", case("headOfHousehold", "1000000")),
    ("single, $6,000 (under $1,000 of tax: no estimated payments required)", case("single", "6000")),
    ("expenses more than income", case("single", "20000", "25000")),
    ("zero income", case("single", "0")),
    ("blank and negative entries", {"status": "married", "income": "", "expenses": "-500"}),
    ("non-numeric income, unknown status counts as single", {"status": "widow", "income": "abc", "expenses": "10"}),
    ("unknown status counts as single", {"status": "widow", "income": "52000", "expenses": "2000"}),
]


def check_schedules():
    for status, rows in SCHEDULES.items():
        for (o0, b0, p0), (o1, b1, _) in zip(rows, rows[1:]):
            want = F(b0) + F(p0, 100) * (o1 - o0)
            assert F(b1) == want, f"{status} row over {o1}: schedule says {b1}, bands give {want}"


def main():
    check_schedules()
    assert quarter(F(1800)) == 450, "Pub 505 (2026) chapter 2: $1,800 of estimated tax is $450 a quarter"
    out = {"tolerance": 0.005, "cases": [{"name": n, "input": c, "expected": expected(c)} for n, c in CASES]}
    print(json.dumps(out, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
