"""Independent reference for data/test-vectors/federal.json (the federal paycheck engine).

Written from the 2026 IRS publications, not from the C# or JS code or from data/tax/2026/: the tables below are
a separate transcription of Pub 15-T (2026), so a typo in the data file makes the tests fail. Exact fractions.

W-2 (employee): federal income tax withholding by Pub 15-T Worksheet 1A with a 2020-or-later Form W-4: Step 4(a)
other income added and Step 4(b) deductions subtracted from annual wages (lines 1d-1i), line 1g zero and the Step 2
checkbox schedules when the Step 2 box is checked, Step 3 credits taken off per period (lines 3a-3c). The tax for the
period (line 3c) is rounded to the nearest dollar (halves up, Pub 15-T "Rounding"), then the Step 4(c) extra amount
is added as entered, to the cent (lines 4a-4b). Social Security 6.2% and Medicare 1.45% of the paycheck (Pub 15),
each rounded to the cent; the W-4 doesn't change them.
Pre-tax payroll deductions per paycheck, capped at the pay: a 401(k) elective deferral isn't wages for income tax
withholding but is for Social Security and Medicare (Pub 15 section 15, Retirement and pension plans, item 2); HSA
contributions through a section 125 cafeteria plan aren't wages for either (Pub 15 section 5, Health savings
accounts); section 125 health premiums are treated as accident and health benefits, exempt from both (Pub 15
section 15, Cafeteria plan benefits; Pub 15-B Table 2-1). Line 1a uses the income-tax wages; the notes compare
yearly Social Security and Medicare wages with the wage base and the Additional Medicare threshold. Take-home is
pay minus the deductions and the taxes. No year-to-date: notes flag yearly pay
over the Social Security wage base ($184,500) or the Additional Medicare threshold ($200,000).
1099 (contractor): nothing withheld. Self-employment tax on 92.35% of yearly net (12.4% up to the wage base, 2.9%
on all; IRS Topic 554), none when 92.35% of yearly net is under $400 (Schedule SE (2026) line 4c: "If less than
$400, stop; you don't owe self-employment tax."), plus an income tax estimate on yearly net minus half the SE tax, through the same 2026
schedules; per pay period and rounded to the cent. No QBI deduction, no Additional Medicare. W-4 entries and
payroll deductions don't apply.

The IRS wage-bracket table (Pub 15-T 2026, weekly, Forms W-4 2020 or later) is the outside check: at the middle of
each bracket the percentage method must give the table's amount, in both the standard and Step 2 checkbox columns.
Worksheet 2 is a second one: it applies Steps 4(a) and 4(b) to the weekly wage before the table lookup, so those
entries must land on the table amount for the adjusted wage. main() asserts both.
Yearly pay: a salary for the year instead of pay per period is divided by the pay periods and rounded to the cent.
Hourly pay: an hourly rate and hours per week instead of pay. An employee gets time and one-half for hours over 40 in
a workweek (FLSA, U.S. Department of Labor "Overtime Pay"); a contractor gets the rate for every hour. The paycheck is
the weekly gross x 52 / pay periods, rounded to the cent, and then taxed like any other pay.

State: a state code adds the state's income tax. For 2026 the states here have none on wages (Texas Comptroller,
Florida DOR, Nevada Constitution Art. 10 Sec. 1(9), New Hampshire DRA, South Dakota DOR, Tennessee DOR GEN-34, State
of Wyoming, Alaska Office of the State Assessor), so it is zero, cited to the state's source, for employees and
contractors alike.
State payroll programs (employee-paid state insurance), W-2 only: rate x the program's wages for the paycheck, to the
cent, where a program's wages are pay less the pre-tax deductions it excludes. Alaska unemployment insurance: 0.50% on
wages up to $54,200 a year (Alaska DOL Employment Security Tax FAQ, 2026), excluding 401(k), HSA and section 125
health premiums (Employment Security Tax Handbook, Retirement Plans and Section 125 Cafeteria Plans). Like Social
Security, the yearly wage base is a note, not tracked: overWageBase when the program's wages for the year pass it.
Washington (ESD Employer Wage Reporting and Premiums Toolkit v25.1, June 2026), on gross wages with no pre-tax
deduction excluded: Paid Family and Medical Leave, gross wages x 0.0113 x 0.7143 (the employee share) up to the
$184,500 Social Security cap; WA Cares, gross wages x 0.0058, no cap.
Programs aren't taxes: take-home is pay minus deductions, taxes and programs.

The trace ("Show the math") lists every step in order as {id, amount, source}: amounts unrounded unless the step
itself rounds, source the key of the publication it comes from (None for plain arithmetic).

Run: python tools/test-vectors/federal.py > data/test-vectors/federal.json
"""
import json
from fractions import Fraction as F

PERIODS = {"weekly": 52, "biweekly": 26, "semimonthly": 24, "monthly": 12}
WEEKS_PER_YEAR = 52
OVERTIME_AFTER_HOURS, OVERTIME_MULTIPLIER = 40, F(3, 2)  # DOL, Overtime Pay: over 40 in a workweek, time and one-half
LINE_1G = {"single": 8600, "married": 12900, "headOfHousehold": 8600}
LINE_1G_STEP2_CHECKED = 0  # Worksheet 1A line 1g: "If the box in Step 2 of Form W-4 is checked, enter -0-."
# Pub 15-T 2026, Annual Percentage Method, STANDARD schedules: (at least, tentative amount, percent over "at least").
TABLES = {
    "single": [(0, "0", 0), (7500, "0", 10), (19900, "1240", 12), (57900, "5800", 22), (113200, "17966", 24),
               (209275, "41024", 32), (263725, "58448", 35), (648100, "192979.25", 37)],
    "married": [(0, "0", 0), (19300, "0", 10), (44100, "2480", 12), (120100, "11600", 22), (230700, "35932", 24),
                (422850, "82048", 32), (531750, "116896", 35), (788000, "206583.50", 37)],
    "headOfHousehold": [(0, "0", 0), (15550, "0", 10), (33250, "1770", 12), (83000, "7740", 22), (121250, "16155", 24),
                        (217300, "39207", 32), (271750, "56631", 35), (656150, "191171", 37)],
}
# Pub 15-T 2026, Annual Percentage Method, Form W-4 Step 2 Checkbox schedules (same columns).
TABLES_STEP2_CHECKED = {
    "single": [(0, "0", 0), (8050, "0", 10), (14250, "620", 12), (33250, "2900", 22), (60900, "8983", 24),
               (108938, "20512", 32), (136163, "29224", 35), (328350, "96489.63", 37)],
    "married": [(0, "0", 0), (16100, "0", 10), (28500, "1240", 12), (66500, "5800", 22), (121800, "17966", 24),
                (217875, "41024", 32), (272325, "58448", 35), (400450, "103291.75", 37)],
    "headOfHousehold": [(0, "0", 0), (12075, "0", 10), (20925, "885", 12), (45800, "3870", 22), (64925, "8077.50", 24),
                        (112950, "19603.50", 32), (140175, "28315.50", 35), (332375, "95585.50", 37)],
}
# States with no income tax on wages, and the source key each one cites.
STATES_NONE = {"TX": "tx-comptroller", "FL": "fl-dor", "NV": "nv-constitution", "NH": "nh-dra", "SD": "sd-dor",
               "TN": "tn-dor", "WY": "wy-about", "AK": "ak-tax-facts", "WA": "wa-dor-income-tax"}
# Employee-paid state payroll programs: (id, rate, yearly wage base or None, deductions excluded from its wages, source).
PROGRAMS = {"AK": [("ui", F("0.005"), 54200, ("k401", "hsa", "section125"), "ak-estax-faq")],
            "WA": [("pfml", F("0.0113") * F("0.7143"), 184500, (), "wa-esd-toolkit"),
                   ("wacares", F("0.0058"), None, (), "wa-esd-toolkit")]}
# Which taxes each pre-tax deduction is excluded from: (income tax withholding, Social Security and Medicare).
PRETAX_EXEMPT = {"k401": (True, False), "hsa": (True, True), "section125": (True, True)}
SS_RATE, SS_BASE = F("0.062"), 184500
MEDICARE_RATE, ADDITIONAL_THRESHOLD = F("0.0145"), 200000
SE_FACTOR, SE_SS, SE_MEDICARE = F("0.9235"), F("0.124"), F("0.029")
SE_MINIMUM = 400  # Schedule SE (2026) line 4c

# Pub 15-T 2026 weekly wage-bracket rows containing these wages (Forms W-4 2020 or later), standard withholding.
IRS_WEEKLY = {
    ("single", 600): 30, ("single", 700): 42, ("single", 1000): 78, ("single", 1200): 102,
    ("married", 600): 0, ("married", 700): 8, ("married", 1000): 38, ("married", 1200): 60,
    ("headOfHousehold", 600): 14, ("headOfHousehold", 700): 24, ("headOfHousehold", 1000): 57, ("headOfHousehold", 1200): 81,
}
# The same rows, Form W-4 Step 2 Checkbox withholding column.
IRS_WEEKLY_STEP2_CHECKED = {
    ("single", 600): 51, ("single", 700): 69, ("single", 1000): 135, ("single", 1200): 180,
    ("married", 600): 30, ("married", 700): 42, ("married", 1000): 78, ("married", 1200): 102,
    ("headOfHousehold", 600): 41, ("headOfHousehold", 700): 53, ("headOfHousehold", 1000): 101, ("headOfHousehold", 1200): 145,
}


def half_up(x, places=0):
    q = F(10) ** places
    return F(int(x * q + F(1, 2)), q) if x >= 0 else -half_up(-x, places)


def table_row(status, adjusted, step2=False):
    """The schedule row for the amount: (A at least, C tentative amount, D rate)."""
    tables = TABLES_STEP2_CHECKED if step2 else TABLES
    at_least, tentative, pct = [row for row in tables[status] if adjusted >= row[0]][-1]
    return F(at_least), F(tentative), F(pct, 100)


def annual_table_tax(status, adjusted, step2=False):
    at_least, tentative, rate = table_row(status, adjusted, step2)
    return tentative + rate * (adjusted - at_least)


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def table_steps(prefix, status, adjusted, step2=False):
    at_least, tentative, rate = table_row(status, adjusted, step2)
    return [step(f"{prefix}.bracketStart", at_least, "p15t"), step(f"{prefix}.bracketBase", tentative, "p15t"),
            step(f"{prefix}.bracketRate", rate, "p15t"),
            step(f"{prefix}.annualTentative", tentative + rate * (adjusted - at_least), "p15t")]


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError):
        return F(0)
    return v if v > 0 else F(0)


def money(x):
    return None if x is None else float(x)


def gross_pay(case, periods):
    """Pay for the period, and the overtime part of it (None unless an hourly employee)."""
    hourly = case.get("hourly")
    if hourly is None:
        if "annualPay" in case:
            return half_up(num(case["annualPay"]) / periods, 2), None
        return num(case["pay"]), None
    rate, hours = num(hourly.get("rate")), num(hourly.get("hoursPerWeek"))
    if case["type"] != "w2":
        return half_up(rate * hours * WEEKS_PER_YEAR / periods, 2), None
    overtime_hours = max(F(0), hours - OVERTIME_AFTER_HOURS)
    overtime_weekly = rate * OVERTIME_MULTIPLIER * overtime_hours
    weekly = rate * (hours - overtime_hours) + overtime_weekly
    return (half_up(weekly * WEEKS_PER_YEAR / periods, 2),
            half_up(overtime_weekly * WEEKS_PER_YEAR / periods, 2))


def expected(case):
    periods, status = PERIODS[case["frequency"]], case["status"]
    pay, overtime = gross_pay(case, periods)
    annual = pay * periods
    out = {k: None for k in ("incomeTax", "socialSecurity", "medicare", "totalTax", "takeHome", "centsPerDollar",
                             "pretaxDeductions", "stateIncomeTax", "selfEmploymentTax", "incomeTaxEstimate", "setAside",
                             "setAsidePercent", "programsTotal")}
    out["programs"] = []
    state = case.get("state")
    state_tax = F(0) if state else None  # every state here taxes no wages
    out["grossPay"] = money(pay)
    out["overtimePay"] = money(overtime)
    trace = [step("gross.pay", pay)]
    if overtime is not None:
        trace.append(step("gross.overtime", overtime, "dol-overtime"))
    out["overWageBase"] = annual > SS_BASE
    out["overAdditionalMedicare"] = annual > ADDITIONAL_THRESHOLD
    if case["type"] == "w2":
        entered = {k: num(v) for k, v in case.get("pretax", {}).items()}
        deducted = min(pay, sum(entered.values(), F(0)))
        income_wages = pay - min(pay, sum((v for k, v in entered.items() if PRETAX_EXEMPT[k][0]), F(0)))
        fica_wages = pay - min(pay, sum((v for k, v in entered.items() if PRETAX_EXEMPT[k][1]), F(0)))
        out["overWageBase"] = fica_wages * periods > SS_BASE
        out["overAdditionalMedicare"] = fica_wages * periods > ADDITIONAL_THRESHOLD
        annual = income_wages * periods  # Worksheet 1A lines 1a-1c
        w4 = case.get("w4", {})
        step2 = bool(w4.get("step2"))
        line_1g = LINE_1G_STEP2_CHECKED if step2 else LINE_1G[status]
        adjusted = max(F(0), annual + num(w4.get("step4a")) - (num(w4.get("step4b")) + line_1g))  # lines 1c-1i
        tentative = annual_table_tax(status, adjusted, step2) / periods  # line 2h
        after_credits = max(F(0), tentative - num(w4.get("step3")) / periods)  # lines 3a-3c
        income = half_up(after_credits) + half_up(num(w4.get("step4c")), 2)  # lines 4a-4b
        ss, med = half_up(fica_wages * SS_RATE, 2), half_up(fica_wages * MEDICARE_RATE, 2)
        total = income + ss + med + (state_tax or 0)
        programs, program_steps = [], []
        for pid, rate, base, excludes, source in PROGRAMS.get(state, []):
            wages = pay - min(pay, sum((v for k, v in entered.items() if k in excludes), F(0)))
            amount = half_up(wages * rate, 2)
            programs.append({"id": pid, "amount": money(amount), "overWageBase": base is not None and wages * periods > base})
            program_steps += [step(f"program.{pid}.wages", wages, source), step(f"program.{pid}.amount", amount, source)]
        programs_total = sum((F(str(x["amount"])) for x in programs), F(0))
        trace += [step("pretax.deductions", deducted),
                  step("federal.wages", income_wages, "p15t"), step("federal.annualWages", annual, "p15t"),
                  step("federal.step4a", num(w4.get("step4a")), "p15t"),
                  step("federal.step4b", num(w4.get("step4b")), "p15t"),
                  step("federal.line1g", line_1g, "p15t"), step("federal.adjustedAnnual", adjusted, "p15t")]
        trace += table_steps("federal", status, adjusted, step2)
        trace += [step("federal.tentative", tentative, "p15t"),
                  step("federal.step3PerPeriod", num(w4.get("step3")) / periods, "p15t"),
                  step("federal.afterCredits", after_credits, "p15t"),
                  step("federal.rounded", half_up(after_credits), "p15t"),
                  step("federal.step4c", half_up(num(w4.get("step4c")), 2), "p15t"),
                  step("federal.withholding", income, "p15t"),
                  step("fica.wages", fica_wages, "p15"), step("fica.socialSecurity", ss, "p15"),
                  step("fica.medicare", med, "p15")]
        if state:
            trace.append(step("state.incomeTax", state_tax, STATES_NONE[state]))
        trace += program_steps
        take_home = pay - deducted - total - programs_total
        trace += [step("total.taxes", total), step("total.takeHome", take_home)]
        out.update(incomeTax=money(income), socialSecurity=money(ss), medicare=money(med), totalTax=money(total),
                   stateIncomeTax=money(state_tax),
                   pretaxDeductions=money(deducted), takeHome=money(take_home),
                   programs=programs, programsTotal=money(programs_total),
                   centsPerDollar=None if pay == 0 else int(half_up(total / pay * 100)))
    else:
        base = annual * SE_FACTOR
        owes = base >= SE_MINIMUM
        se_ss = min(base, F(SS_BASE)) * SE_SS if owes else F(0)
        se_med = base * SE_MEDICARE if owes else F(0)
        se_annual = se_ss + se_med
        adjusted = max(F(0), annual - se_annual / 2 - LINE_1G[status])
        se = half_up(se_annual / periods, 2)
        income = half_up(annual_table_tax(status, adjusted) / periods, 2)
        aside = se + income + (state_tax or 0)
        trace += [step("se.annualNet", annual, "tc554"), step("se.base", base, "tc554"),
                  step("se.socialSecurity", se_ss, "tc554"),
                  step("se.medicare", se_med, "tc554"), step("se.annual", se_annual, "tc554"),
                  step("se.perPeriod", se, "tc554"),
                  step("income.deductibleHalf", se_annual / 2, "tc554"),
                  step("income.line1g", LINE_1G[status], "p15t"),
                  step("income.adjustedAnnual", adjusted, "p15t")]
        trace += table_steps("income", status, adjusted)
        trace.append(step("income.perPeriod", income, "p15t"))
        if state:
            trace.append(step("state.incomeTax", state_tax, STATES_NONE[state]))
        trace += [step("total.setAside", aside), step("total.takeHome", pay - aside)]
        out.update(selfEmploymentTax=money(se), incomeTaxEstimate=money(income), setAside=money(aside),
                   stateIncomeTax=money(state_tax),
                   takeHome=money(pay - aside),
                   setAsidePercent=None if pay == 0 else float(round(aside / pay * 100, 6)))
    out["trace"] = trace
    return out


def case(type_, pay, frequency="weekly", status="single", pretax=None, hourly=None, annual=None, state=None, **w4):
    c = {"type": type_, "pay": pay, "frequency": frequency, "status": status}
    if state:
        c["state"] = state
    if annual is not None:
        c["annualPay"] = annual
    if hourly:
        c["hourly"] = hourly
    if w4:
        c["w4"] = w4
    if pretax:
        c["pretax"] = pretax
    return c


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
    ("1099 $8 weekly single (under $400 of net earnings: no self-employment tax)", case("1099", "8")),
    # Form W-4 Step 2 box checked (multiple jobs or spouse works).
    ("W-2 $1,000 weekly single, Step 2 checked", case("w2", "1000", step2=True)),
    ("W-2 $700 weekly married, Step 2 checked", case("w2", "700", status="married", step2=True)),
    ("W-2 $1,200 weekly head of household, Step 2 checked", case("w2", "1200", status="headOfHousehold", step2=True)),
    ("W-2 $9,500 semimonthly married, Step 2 checked (32% bracket)", case("w2", "9500", "semimonthly", "married", step2=True)),
    # Step 3 credits ($2,200 per child under 17, $500 per other dependent on the 2026 form).
    ("W-2 $1,000 weekly single, Step 3 $2,200", case("w2", "1000", step3="2200")),
    ("W-2 $2,400 biweekly married, Step 3 $2,700", case("w2", "2400", "biweekly", "married", step3="2700")),
    ("W-2 $700 weekly single, Step 3 more than the tax", case("w2", "700", step3="6600")),
    # Step 4(a) other income and 4(b) deductions.
    ("W-2 $900 weekly single, Step 4(a) $5,200", case("w2", "900", step4a="5200")),
    ("W-2 $1,100 weekly single, Step 4(b) $5,200", case("w2", "1100", step4b="5200")),
    ("W-2 $1,500 weekly married, Step 4(b) $25,000 (overtime and tips)", case("w2", "1500", status="married", step4b="25000")),
    ("W-2 $500 weekly single, Step 4(b) more than wages", case("w2", "500", step4b="40000")),
    # Step 4(c) extra withholding, added as entered.
    ("W-2 $1,000 weekly single, Step 4(c) $20", case("w2", "1000", step4c="20")),
    ("W-2 $700 weekly single, Step 3 more than the tax, Step 4(c) $12.34", case("w2", "700", step3="6600", step4c="12.34")),
    # Everything at once.
    ("W-2 $3,000 biweekly head of household, every W-4 step",
     case("w2", "3000", "biweekly", "headOfHousehold", step2=True, step3="2200", step4a="3000", step4b="6000", step4c="15")),
    # Blank or negative entries count as zero.
    ("W-2 $1,000 weekly single, blank and negative W-4 entries",
     case("w2", "1000", step2=False, step3="", step4a="-500", step4b="abc", step4c="-5")),
    # A contractor has no W-4: entries are ignored.
    ("1099 $1,000 weekly single, W-4 entries ignored", case("1099", "1000", step2=True, step3="2200", step4c="50")),
    # Pre-tax payroll deductions, per paycheck.
    ("W-2 $1,000 weekly single, 401(k) $100", case("w2", "1000", pretax={"k401": "100"})),
    ("W-2 $1,000 weekly single, section 125 $50", case("w2", "1000", pretax={"section125": "50"})),
    ("W-2 $1,000 weekly single, HSA $40", case("w2", "1000", pretax={"hsa": "40"})),
    ("W-2 $2,500 semimonthly married, all three deductions",
     case("w2", "2500", "semimonthly", "married", pretax={"k401": "150", "hsa": "75", "section125": "120.50"})),
    ("W-2 $3,000 biweekly head of household, deductions and every W-4 step",
     case("w2", "3000", "biweekly", "headOfHousehold", pretax={"k401": "300", "section125": "100"},
          step2=True, step3="2200", step4a="3000", step4b="6000", step4c="15")),
    ("W-2 $300 weekly single, section 125 more than pay", case("w2", "300", pretax={"section125": "500"})),
    ("W-2 $4,000 weekly single, section 125 $200 (over the wage base, under Additional Medicare)",
     case("w2", "4000", pretax={"section125": "200"})),
    ("W-2 $1,000 weekly single, blank and negative deductions",
     case("w2", "1000", pretax={"k401": "", "hsa": "-40", "section125": "abc"})),
    ("1099 $1,000 weekly single, deductions ignored", case("1099", "1000", pretax={"k401": "100", "section125": "50"})),
    # Hourly pay: rate and hours per week; overtime over 40 hours at time and one-half.
    ("W-2 $22.50/hour, 40 hours, weekly single", case("w2", "", hourly={"rate": "22.50", "hoursPerWeek": "40"})),
    ("W-2 $22.50/hour, 45 hours, biweekly single", case("w2", "", "biweekly", hourly={"rate": "22.50", "hoursPerWeek": "45"})),
    ("W-2 $18/hour, 50 hours, semimonthly married",
     case("w2", "", "semimonthly", "married", hourly={"rate": "18", "hoursPerWeek": "50"})),
    ("W-2 $15.75/hour, 25 hours, monthly head of household",
     case("w2", "", "monthly", "headOfHousehold", hourly={"rate": "15.75", "hoursPerWeek": "25"})),
    ("W-2 $22.37/hour, 47 hours, weekly single (overtime rate in fractions of a cent)",
     case("w2", "", hourly={"rate": "22.37", "hoursPerWeek": "47"})),
    ("W-2 $30/hour, 60 hours, biweekly married, with deductions and W-4",
     case("w2", "", "biweekly", "married", pretax={"k401": "200", "section125": "85"},
          hourly={"rate": "30", "hoursPerWeek": "60"}, step3="2200", step4b="12500")),
    ("W-2 hourly ignores the pay box", case("w2", "5000", hourly={"rate": "20", "hoursPerWeek": "40"})),
    ("W-2 hourly, blank rate and negative hours", case("w2", "", hourly={"rate": "", "hoursPerWeek": "-10"})),
    ("1099 $40/hour, 45 hours, weekly single (no overtime for contractors)",
     case("1099", "", hourly={"rate": "40", "hoursPerWeek": "45"})),
    # Yearly pay: salary for the year, divided by the pay periods and rounded to the cent.
    ("W-2 $60,000 a year, biweekly single", case("w2", "", "biweekly", annual="60000")),
    ("W-2 $75,000 a year, semimonthly married", case("w2", "", "semimonthly", "married", annual="75000")),
    ("W-2 $50,000 a year, weekly head of household (rounds to the cent)", case("w2", "", status="headOfHousehold", annual="50000")),
    ("W-2 yearly pay ignores the pay box", case("w2", "5000", "monthly", annual="36000")),
    ("W-2 hourly wins over yearly pay", case("w2", "", annual="90000", hourly={"rate": "20", "hoursPerWeek": "40"})),
    ("W-2 yearly pay blank", case("w2", "", "biweekly", annual="")),
    ("1099 $80,000 a year, monthly single", case("1099", "", "monthly", annual="80000")),
    # States with no income tax on wages: zero, cited to the state's own source.
    ("W-2 $60,000 a year, biweekly single, Texas", case("w2", "", "biweekly", annual="60000", state="TX")),
    ("W-2 $22.50/hour, 45 hours, biweekly single, Florida",
     case("w2", "", "biweekly", hourly={"rate": "22.50", "hoursPerWeek": "45"}, state="FL")),
    ("W-2 $2,500 semimonthly married, Nevada, deductions and W-4",
     case("w2", "2500", "semimonthly", "married", pretax={"k401": "150"}, state="NV", step3="2200")),
    ("W-2 $4,000 weekly single, New Hampshire", case("w2", "4000", state="NH")),
    ("W-2 $1,000 weekly head of household, South Dakota", case("w2", "1000", status="headOfHousehold", state="SD")),
    ("W-2 $5,000 monthly married, Tennessee", case("w2", "5000", "monthly", "married", state="TN")),
    ("1099 $80,000 a year, monthly single, Wyoming", case("1099", "", "monthly", annual="80000", state="WY")),
    ("W-2 $16/hour, 45 hours, weekly single, Nevada", case("w2", "", hourly={"rate": "16", "hoursPerWeek": "45"}, state="NV")),
    # Alaska: no income tax, but employee unemployment insurance on wages less 401(k), HSA and section 125.
    ("W-2 $61,000 a year, biweekly single, Alaska", case("w2", "", "biweekly", annual="61000", state="AK")),
    ("W-2 $2,500 semimonthly married, Alaska, 401(k) and section 125 (excluded from UI wages)",
     case("w2", "2500", "semimonthly", "married", pretax={"k401": "150", "section125": "120"}, state="AK")),
    ("W-2 $1,100 weekly single, Alaska (UI wage base passed in the year)", case("w2", "1100", state="AK")),
    ("W-2 $29.33/hour, 45 hours, weekly single, Alaska",
     case("w2", "", hourly={"rate": "29.33", "hoursPerWeek": "45"}, state="AK")),
    ("1099 $61,000 a year, monthly single, Alaska (no employee programs)", case("1099", "", "monthly", annual="61000", state="AK")),
    # Washington: no income tax; Paid Family and Medical Leave and WA Cares on gross wages (deductions don't lower them).
    ("W-2 $62,990 a year, biweekly single, Washington", case("w2", "", "biweekly", annual="62990", state="WA")),
    ("W-2 $2,500 semimonthly married, Washington, 401(k) and section 125 (premiums still on gross)",
     case("w2", "2500", "semimonthly", "married", pretax={"k401": "150", "section125": "120"}, state="WA")),
    ("W-2 $8,000 biweekly single, Washington (Paid Leave cap passed; WA Cares has none)", case("w2", "8000", "biweekly", state="WA")),
    ("W-2 $17.13/hour, 40 hours, weekly single, Washington",
     case("w2", "", hourly={"rate": "17.13", "hoursPerWeek": "40"}, state="WA")),
    ("1099 $62,990 a year, monthly single, Washington (no employee programs)", case("1099", "", "monthly", annual="62990", state="WA")),
]


def main():
    # Outside check: the percentage method lands on the IRS weekly wage-bracket amounts.
    for (status, wage), irs in IRS_WEEKLY.items():
        got = expected(case("w2", str(wage), "weekly", status))["incomeTax"]
        assert got == irs, f"{status} ${wage}: percentage method {got}, IRS wage bracket {irs}"
    for (status, wage), irs in IRS_WEEKLY_STEP2_CHECKED.items():
        got = expected(case("w2", str(wage), "weekly", status, step2=True))["incomeTax"]
        assert got == irs, f"{status} ${wage} Step 2 checked: percentage method {got}, IRS wage bracket {irs}"
    # Worksheet 2 lines 1c-1h: Steps 4(a) and 4(b) move the weekly wage by the entry / 52 before the lookup.
    for (status, wage), irs in IRS_WEEKLY.items():
        for pay, w4 in ((wage - 100, {"step4a": "5200"}), (wage + 100, {"step4b": "5200"})):
            got = expected(case("w2", str(pay), "weekly", status, **w4))["incomeTax"]
            assert got == irs, f"{status} ${pay} {w4}: percentage method {got}, IRS wage bracket at ${wage} {irs}"
    out = {"tolerance": 0.005, "cases": []}
    for name, c in CASES:
        out["cases"].append({"name": name, "input": c, "expected": expected(c)})
    print(json.dumps(out, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
