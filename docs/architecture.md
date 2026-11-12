# Paycheck Calculator Site — Architecture & Tax-Data Model

Oct 25, 2026 · Joe

> This file is the source of truth for the plan. It was exported from the original Claude doc
> (https://claude.ai/artifact/AKTx27owALZENtzzjqcaat) on Oct 25, 2026; edit it here, in a pull request, from now on.

## Overview

Build the paycheck site the same way as SumTakeoff: a pure C# tax engine with a vanilla-JavaScript mirror, both checked against shared test vectors, and ASP.NET Core Razor Pages exported to static HTML on Azure Static Web Apps. SumTakeoff's Spanish paycheck calculator already does the federal half, so the new site starts from proven code.

- **Goal:** rank for the 153 state paycheck keywords (about 425K searches a month) plus hourly, overtime, time card, PTO and 1099 tools.
- **Constraints:** Google treats pay and tax pages as Your Money or Your Life, so accuracy, sourcing and freshness are ranking factors. Ads never sit between the inputs and the answer.
- **Why this stack:** same tooling, CI and deploy steps as SumTakeoff, and Claude Code already knows the conventions. Static output means no server, no database and no salary data stored.
- **Domain:** SumTakeHome.com, registered Oct 25, 2026.

## Site architecture

A new repo copies SumTakeoff's skeleton: a pure C# core, Razor Pages, one vanilla JavaScript module per calculator, and shared test vectors.

Every result is computed twice and checked against the same vectors:

```mermaid
flowchart LR
    data["<b>Tax data</b><br/>data/tax/2026/*.json<br/>every value cites a source"]
    engine["<b>C# tax engine</b><br/>Pay.Core, pure functions<br/>result + trace per step"]
    js["<b>JavaScript mirror</b><br/>vanilla ES module<br/>live results as you type"]
    pages["<b>Razor Pages</b><br/>render every page at build<br/>results work without JS"]
    export["<b>Static export</b><br/>export-static.js to HTML<br/>Azure Static Web Apps"]
    reader["<b>Reader</b><br/>instant page, live results<br/>no salary data stored"]

    data --> engine
    data --> js
    engine -. "same test vectors in CI" .- js
    engine --> pages
    js --> pages
    pages --> export
    export --> reader
```

The C# engine renders every result into the static HTML, so pages work without JavaScript. The JS mirror updates results as the reader types, and CI fails if the two ever disagree.

| Layer | Choice | From SumTakeoff |
| --- | --- | --- |
| Tax engine | `Pay.Core`: pure C# records and static `Calculate` methods, no web references | Starts from `PaycheckTaxCalculator` and `TaxTables` |
| Pages | ASP.NET Core Razor Pages on .NET 10, one page per calculator, listed in a `SiteCatalog` | Same pattern |
| Live results | One vanilla ES module per calculator mirroring the C#; no frameworks, no build step | Same pattern |
| Tax data | `data/tax/<year>/` JSON; every value names its source publication and URL | Extends `data/tax/2026.json` |
| Tests | xUnit for C# and Node's built-in runner for JS, both on `data/test-vectors/`; expected values from an independent Python script | Same pattern |
| Export and hosting | `tools/export-static.js` to HTML on Azure Static Web Apps (Free), preview URL per pull request | Same pattern |
| CI/CD | GitHub Actions: build, test both languages, export, deploy | Same workflow |
| Ads | `_AdSlot` partial, below results and in-content only, off until enabled | Same partial |

**URL structure**

```
/                                    national paycheck calculator
/texas-paycheck-calculator           one page per state + DC, salary/hourly toggle
/new-york-city-paycheck-calculator   local variants
/overtime-calculator                 standalone tools
/time-card-calculator
/pto-calculator
/salary-to-hourly-calculator
/1099-tax-calculator
/methodology  /sources  /changelog  /about
```

Slugs follow SumTakeoff's rule: lowercase, no trailing slash, never changed after launch. Each state slug matches its main search term; hourly and abbreviation searches ("TX paycheck calculator") are covered by the toggle, title and FAQ, not by separate thin pages.

**Each state page contains**

1. The calculator, prefilled for that state, with a salary/hourly toggle.
2. Results as line items: gross, federal, Social Security, Medicare, state, local, state payroll programs, net.
3. A "show the math" panel generated from the engine's trace.
4. "How [State] taxes your paycheck," generated from that state's data file.
5. A worked example pre-rendered at build time.
6. Sources with links, the tax year, a last-updated date and, once a credentialed reviewer has signed off, the reviewer byline.
7. Links to neighboring states and related tools.

## Tax engine

The engine is one static C# method with a JavaScript twin: inputs plus a tax year's data in, line items plus a step-by-step trace out. Steps 1, 3, 4 and 5 below already exist in SumTakeoff's `PaycheckTaxCalculator`; the new work is W-4 adjustments, pre-tax deductions, states and localities.

```csharp
public static PaycheckResult Calculate(PaycheckInput input, TaxYear data);

public sealed record PaycheckResult(
    LineItems PerPeriod,              // gross, federal, ss, medicare, state, local, programs, net
    LineItems Annual,
    IReadOnlyList<TraceStep> Trace);  // every step, in order

public sealed record TraceStep(
    string Id,                        // "federal.adjustedAnnual"
    double Amount,                    // unrounded unless the step itself rounds
    string? Source);                  // key into the year's sources.json; null for plain arithmetic
```

The JavaScript module exports a pure `computePaycheck` with the same inputs, outputs and trace. The vectors check every trace step's id, amount and source, in order, against the Python reference.

The wording for each step lives in one place, `src/Pay.Web/Site/TraceLabels.json`: a label, a formula in words and a format (money or percent) per id. The server render reads it and pages inline it for the JavaScript, so both engines show the same words, and the wording can change without touching the engines. Tests fail if an id the engines emit has no wording or a wording entry is unused. The file never holds tax figures.

**Calculation order**

1. **Gross pay.** Salary per pay period, or an hourly rate and hours per week. Hourly pay is figured per workweek, with overtime from data (federal: over 40 hours a week at time and one-half, from the Department of Labor; state rules such as California's daily overtime later), then weekly pay × 52 ÷ pay periods, rounded to the cent. Semimonthly and monthly paychecks are therefore an average. Contractors get no overtime.
2. **Pre-tax deductions.** 401(k), HSA and Section 125 health premiums, per paycheck and capped at the pay. Each reduces different taxes: a 401(k) lowers income tax but not FICA (Pub 15 section 15), while an HSA through a cafeteria plan and Section 125 premiums lower both (Pub 15 section 5; Pub 15-B Table 2-1). The federal treatment is sourced data (`pretax` in `federal.json`); states differ, so each state gets its own flags. Take-home is pay minus deductions and taxes.
3. **Annualize.** Per-period taxable wages × pay periods, as IRS Publication 15-T's percentage method requires.
4. **Federal income tax withholding.** Publication 15-T's percentage method (Worksheet 1A) for the 2020+ W-4: Step 4(a) other income is added and Step 4(b) deductions subtracted from annual wages; a checked Step 2 box sets line 1g to zero and uses the Step 2 checkbox schedules; Step 3 credits come off per period. The tax for the period is rounded to the dollar, then the Step 4(c) extra is added as entered.
5. **FICA.** Social Security up to the annual wage base, Medicare, and Additional Medicare withholding above the threshold. Every rate and limit is data.
6. **State income tax.** Dispatched by the state's method type (next section).
7. **State payroll programs.** Employee shares of state insurance programs, such as Alaska's unemployment insurance, Washington's paid leave and California SDI. Each program in a state's file has a rate, an optional yearly wage base, and the pre-tax deductions it leaves out of its wages (`wages.excludes`; Alaska's leaves out 401(k), HSA and section 125, unlike Social Security), all sourced. W-2 only: rate × the program's wages for the paycheck, to the cent. Like Social Security, passing the wage base is a note, not tracked across paychecks. Programs come out of take-home but aren't part of total taxes. When the source gives a total premium and the employee's share of it (Washington's Paid Leave: 1.13% × 71.43%), the program carries `employeeShare` and the employee pays wages × rate × share, the source's own formula.
8. **Local taxes.** County, city or school-district taxes where the state has them, such as Indiana county taxes.
9. **Net pay and trace.** Net equals gross minus everything above. Round only where the official method rounds, using SumTakeoff's RoundHalfUp in both languages.

**Overtime and tips (2025 law, P.L. 119-21).** Settled October 2026 from the 2026 Publication 15-T and Form W-4: withholding does not treat overtime or tips differently. Worksheet 1A has no line for them, and they stay subject to Social Security and Medicare. The new deductions (qualified tips up to $25,000, the "and-a-half" portion of overtime up to $12,500 or $25,000 married filing jointly, car loan interest, and $6,000 for seniors, with income limits) reach withholding only when the employee enters them in Step 4(b) through the W-4's Deductions Worksheet. So the engine needs no overtime or tip math; pages should say plainly that "no tax on overtime" changes a paycheck only through an updated W-4. A later helper can estimate Step 4(b) from the worksheet, with its caps and limits as sourced data.

## Tax-data model

Each tax year is a folder of JSON files under `data/tax/`, embedded into the C# core. `TaxData` validates a year's files and merges them into one object (each file's top-level sections side by side, with `sources.json` supplying `sources`); `TaxTables` reads that object and pages inline it for the JavaScript. The Node tests merge the same files the same way. Each state file declares one of four method types, and every value points to a source.

```
data/
  tax/
    2026/
      federal.json        pay periods, Pub 15-T line 1g and schedules, estimated-tax threshold
      fica.json           Social Security, Medicare (incl. Additional Medicare), self-employment tax
      states/
        tx.json  in.json  ca.json  ...   one per state + dc
      localities/
        in-counties.json  oh-municipal.json  pa-eit.json  nyc.json
      sources.json        every source: title, URL, publisher, retrieved date
    2027/                 next year, same shape
  test-vectors/
    federal.json  tx.json  in.json  ...   inputs + expected outputs
tools/test-vectors/
  federal.py  states.py   independent Python reference that writes the vectors
```

**State method types**

| Method | What the engine does | Examples (verify each against current law) |
| --- | --- | --- |
| `none` | No state income tax on wages; payroll programs may still apply | AK, FL, NV, NH, SD, TN, TX, WA, WY |
| `flat` | One rate on taxable wages after exemptions | IL, IN, MI, PA, NC, CO, UT, KY |
| `brackets` | Progressive brackets with a standard deduction and exemptions by filing status | NY, NJ, OH, VA, MN, OR |
| `custom` | A named function in code when the state's withholding formula has its own tables | CA, others as found |

**Core types**

```csharp
public enum StateMethod { None, Flat, Brackets, Custom }

public sealed record StateTax(
    string Code,                          // "IN"
    string Name,                          // "Indiana"
    int TaxYear,                          // 2026
    DateOnly EffectiveDate,
    StateMethod Method,
    double? FlatRate,                     // Flat
    IReadOnlyDictionary<FilingStatus, IReadOnlyList<TaxRow>>? Brackets,      // Brackets
    IReadOnlyDictionary<FilingStatus, double>? StandardDeduction,
    IReadOnlyList<Exemption> Exemptions,
    string? CustomFn,                     // Custom: a C# method and its JS twin
    PretaxTreatment Pretax,               // which deductions lower state tax
    OvertimeRule? Overtime,               // e.g. California daily overtime
    IReadOnlyList<PayrollProgram> Programs,   // disability, paid family leave
    string? Localities,                   // "in-counties"
    IReadOnlyList<string> SourceKeys);    // must not be empty

public sealed record PretaxTreatment(bool K401, bool Section125);
public sealed record PayrollProgram(string Name, double Rate, double? WageCap, string SourceKey);
```

`TaxRow` and `FilingStatus` are reused from SumTakeoff's `TaxTables`.

**Example file, illustrative values only**

```json
{
  "code": "IN",
  "name": "Indiana",
  "taxYear": 2026,
  "effectiveDate": "2026-01-01",
  "method": "flat",
  "flatRate": 0.03,
  "exemptions": [{ "type": "personal", "amount": 1000 }],
  "pretax": { "k401": true, "section125": true },
  "programs": [],
  "localities": "in-counties",
  "source": "in-dor-departmental-notice-1",
  "cite": "Rates and exemptions for 2026"
}
```

**Rules the schema enforces**

- Amounts are dollars and rates are decimals, matching SumTakeoff's tax file.
- Every object holding values names its publication in `source`, a key in that year's `sources.json`, and where in the publication in `cite`. A number is sourced by the nearest enclosing object with a `source`.
- Each entry in `sources.json` has a title, an https URL, a publisher and the date the figures were last checked against it (`retrieved`, yyyy-MM-dd).
- Every file has a `taxYear` matching its folder, and no two files in a year define the same top-level section.
- Each `states/<code>.json` merges in as `states.<CODE>` rather than side by side. It must have a `code` matching its file name, a `name`, a `method` (`none`, `flat`, `brackets` or `custom`) and a `source`, with `cite` holding the source's own words for the rule (pages quote it verbatim). Optional `notes` are sourced facts (`text` and `source`) shown under "How [State] taxes your paycheck". Optional `wages` (BLS median annual and hourly pay and employment) and `minimumWage` (the rate in effect for the year's pay, from the state's own agency where it sets one) give each state page its own worked examples; `tools/test-vectors/states.py` transcribes them separately and a test compares. An optional `hourlyNote` (sourced) is added to hourly results, such as Nevada's daily overtime, which the weekly overtime model leaves out. As of the first state pages, only `none` is built; the engine adds a zero `state.incomeTax` step citing the state's source.
- `TaxData.Validate` checks all of this for every year in the C# tests (and on load), so CI fails on any unsourced or malformed value.
- Test vectors come from the Python reference, never from the engine's own output.

## Accuracy and trust

Accuracy is enforced by three layers of tests, and every check is visible to readers. A yearly credentialed review is planned but on hold until traffic justifies its cost (see "Credentialed review: on hold" below).

| Check | What it proves | When it runs |
| --- | --- | --- |
| Independent reference | A Python script re-transcribes the publications and writes the expected values, catching typos in the data files | Whenever tax data changes |
| Golden cases | Results match the IRS's worked examples in Pub 15-T and each state's published examples, to the cent | Every commit, xUnit and Node |
| C# and JS parity | The same vectors run against both engines; any disagreement fails CI | Every commit |
| Spot-checks | Results land within $1 of ADP or a state's own calculator for saved scenarios per state | Every commit (saved expected values) |
| Property tests | Net pay never exceeds gross; more income never lowers tax; Social Security stops at the wage base | Every commit |
| Data validation | No unsourced, malformed or wrong-year values | Every build |
| Credentialed review (on hold) | A CPP, enrolled agent or CPA signs off on the data, results and methodology | Once traffic justifies it, then each January |

**Annual update runbook**

1. Copy `data/tax/2026/` to `data/tax/2027/` once the IRS releases the new Publication 15-T, usually in December.
2. Update federal, FICA and each state's file from its official notice, and `income-tax.json` (rate tables and standard deduction) from the new year's revenue procedure; add the source to `sources.json`.
3. Update the Python reference, regenerate the vectors, then run dotnet test and npm test and fix every failure.
4. If a reviewer is engaged, send the changed files to the reviewer and record `reviewedBy`.
5. Publish, and log every change on the changelog page.

**What readers see:** the tax year and last-updated date on every page, a methodology page (`/methodology`), linked sources (`/sources`, generated from `sources.json`), the reviewer's name and credential, a "report an error" link to the site's contact email, a changelog (`/changelog`, from `Site/Changelog.cs`), and a short disclaimer that results are estimates. The reviewer byline waits until a credentialed reviewer signs off; nothing on the site implies one before then.

**Credentialed review: on hold (decided November 6, 2026).** The site is new (no search clicks yet, ads not yet
enabled), and pages from low-authority sites already rank on page 1 for state terms without naming a reviewer, so a
paid review now would cost more than it could return for a year or more. The tests above remain the accuracy gate.
Revisit when any of these is true:

- the site reaches about 5,000 visits a month from search, or ad revenue would pay for a review within a year;
- Phase 2 is ready to launch, so one review can cover the federal core and the flat-tax states, including Indiana;
- a reader or tester reports an error the tests didn't catch.

The packet, scope, criteria and candidate list in `docs/review/` stay ready; `docs/review-process.md` is the plan for
the session that runs the review.

## Launch phases and build order

Launch with the national calculator and the 9 no-wage-tax states, which cover about 107K searches a month, a quarter of the total, with only federal and FICA math.

**Phases**

1. **Phase 1: federal core.** National calculator, the 9 no-wage-tax states, salary-to-hourly and overtime tools, plus methodology, sources and about pages. Gate: all federal golden cases pass. (The credentialed sign-off is on hold; see "Accuracy and trust".)
2. **Phase 2: flat-tax states.** Add the `flat` method and its states, including Indiana with county tax. Gate: each state's spot-checks pass.
3. **Phase 3: bracket and custom states.** California, New York, New Jersey, Ohio and the rest, plus state payroll programs. Gate: all 50 states and DC pass tests, and review if a reviewer is engaged by then.
4. **Phase 4: local taxes and tools.** NYC and other localities, time card, PTO and 1099 calculators.
5. **Every January:** run the annual update runbook.

**Overtime pages (November 2026).** Keyword research (Ahrefs, US, November 6, 2026) splits overtime searches in two:

- `/overtime-calculator`: pay math for one workweek ("overtime calculator" 17K a month, "time and a half calculator"
  9.1K, "overtime pay calculator" 2.1K, "double time calculator" 350). `OvertimeCalculator` in Pay.Core and its twin
  `overtime.js`, checked against `data/test-vectors/overtime.json` from `tools/test-vectors/overtime.py`. Federal rule
  from `federal.json` (`overtime`); the user may pick double time, never less than the federal multiple. Per paycheck
  equals the paycheck engine's hourly gross pay, and both reference scripts and test suites check it. Take-home pay is
  a link to the paycheck calculator with the hours filled in.
- `/california-overtime-calculator` (November 2026; "california overtime calculator" 600 a month, difficulty 0): one
  rate and the hours on each of the workweek's seven days. Rules in `data/tax/<year>/state-overtime.json`
  (`stateOvertime.CA`, read into `TaxTables.StateOvertime`): time and one-half over 8 up to 12 hours a day, double
  time over 12, the seventh consecutive day of work in the workweek at time and one-half for its first 8 hours and
  double time after, and time and one-half for regular hours over 40 (DLSE Form 55: "40 regular hours", so daily
  overtime hours don't count twice). Seventh-day pay applies only when all seven days have hours (DLSE Manual
  48.1.3.2). `StateOvertimeCalculator` and its twin `state-overtime.js`, checked against
  `data/test-vectors/california-overtime.json` from `tools/test-vectors/california_overtime.py`; golden cases from the
  DLSE Manual (48.1.2.1, 48.1.3.2), the DIR overtime FAQ and DLSE Form 55. The page also shows the federal-only
  figure. Not modeled: alternative workweek schedules, exemptions, industry orders, bonuses.
- `/{state}-overtime-calculator` for Alaska, Nevada and Colorado (November 2026; 10-20 searches a month each): one
  template (`Pages/StateOvertime.cshtml`) and the same engine, driven by `stateOvertime.AK`, `.NV` and `.CO`. Time and
  a half after 8 hours a day (Colorado 12) or 40 a week, never both for the same hours: Alaska's statute excludes daily
  overtime hours from the 40, Nevada's Labor Commissioner (AO-2025-05) and Colorado's COMPS Order #40 (Rule 4.1.2) pay
  whichever is more, which is the same arithmetic. No double time or seventh-day rule (those fields are absent, the
  trace uses `dayot.*` ids). Nevada's daily overtime only below `dailyRateLimit` ($18.00 from July 1, 2026, the Labor
  Commissioner's annual bulletin). Checked against `data/test-vectors/state-overtime.json` from
  `tools/test-vectors/state_overtime.py`, which computes the greater-of form independently; golden cases AO-2025-05's
  two scenarios. Not modeled: exemptions, Alaska's small-employer exemption and flexible work plans, Nevada's agreed
  4/10 schedules, Colorado's 12 consecutive hours across two workdays.
- `/weighted-overtime-calculator` (November 2026; "weighted overtime calculator" 1.1K a month, difficulty 0): up to
  three rates and hours in one workweek plus promised bonuses. The regular rate is all the week's pay over all its
  hours (29 CFR 778.109 and 778.115, quoted from `federal.json`'s `regularRate`), and each overtime hour adds
  (multiple − 1) × that rate (29 CFR 778.110(b)). `WeightedOvertimeCalculator` and its twin `weighted-overtime.js`,
  checked against `data/test-vectors/weighted-overtime.json` from `tools/test-vectors/weighted_overtime.py`, whose
  golden cases are 778.110(a) and (b) and DOL Fact Sheet #23's salary example. Federal rule only, time and a half.
- `/double-time-calculator` (November 2026; "double time calculator" about 350 a month): an hourly rate and hours
  already sorted into regular, time-and-a-half and double-time hours; it doesn't decide which hours are overtime (the
  overtime and California pages do). Time and a half is `federal.json`'s overtime multiple; federal law sets no double
  time (`federal.json`'s `doubleTime` cite, DOL), so the double-time multiple is California's
  (`stateOvertime.CA.doubleTimeMultiplier`). `DoubleTimeCalculator` and its twin `double-time.js`, checked against
  `data/test-vectors/double-time.json` from `tools/test-vectors/double_time.py`; golden case DLSE Form 55's $10 → $15
  and $20 rates.
- `/salary-to-hourly-calculator` (November 2026; Ahrefs, US, November 11, 2026: "salary to hourly calculator" 39K a
  month, "hourly to salary" 33K, "salary to hourly" 30K, "hourly to salary calculator" 30K, "hourly to annual salary
  calculator" 2.7K, "monthly salary to hourly calculator" 700, plus thousands of searches for single amounts such as
  "25 hourly to salary" and "60000 salary to hourly"; difficulty 33-49 for the main terms, under 5 for most single
  amounts): one amount and what it covers
  (hour, week, two weeks, half month, month or year), hours per week (default 40, `federal.json`'s overtime
  threshold) and optional unpaid weeks off. One page covers both directions through the "per" choice, title and FAQ,
  and its lookup tables of common rates and salaries (computed by the engine) answer the single-amount searches. A
  salary becomes an hourly rate by 29 CFR 778.113: reduced to its weekly equivalent (pay × payments a year ÷ 52), then
  divided by the hours it pays for; `federal.json`'s `salaryRate` quotes the rule, and weeks and payments a year are
  `payPeriods` (Pub 15-T). Unpaid weeks shorten the weeks worked; with none, it's exactly the regulation's method.
  Only outputs are rounded, to the cent. `SalaryToHourlyCalculator` and its twin `salary-to-hourly.js`, checked against
  `data/test-vectors/salary-to-hourly.json` from `tools/test-vectors/salary_to_hourly.py`, whose golden cases are
  778.113's four examples ($350 / 35 hours = $10; $375 / 40 = $9.38; $1,560 a month or $780 twice a month at 40 hours
  = $9). Not modeled: overtime (a note when hours pass 40), bonuses, taxes (a link fills in the paycheck calculator).
- `/time-card-calculator` (November 2026; Ahrefs, US, November 11, 2026: "time card calculator" 92K a month, "time
  clock calculator" 90K, "timecard calculator" 54K, "timesheet calculator" 33K, "time card calculator with lunch"
  5.3K, biweekly variants about 1K; one page covers them through its title, two-week option and FAQ): clock-in,
  clock-out and unpaid break minutes for each day of one or two workweeks (Sunday to Saturday labels; start with the
  first day of your workweek). A clock-out earlier than the clock-in ran past midnight. Totals in hours:minutes and
  decimal hours; an optional hourly rate gives pay with federal overtime (`federal.json`'s `overtime`) for each
  workweek on its own (29 CFR 778.104, no averaging over two weeks). Optional rounding of each clock time to the
  nearest 5, 6 or 15 minutes (29 CFR 785.48(b)); the regulation names no tie-break, so an exact midpoint (tenths, 3
  minutes past) rounds up with RoundHalfUp. Breaks under 30 minutes are flagged with 785.18 and 785.19 (rest breaks are
  hours worked; a meal period is ordinarily 30 minutes or more) but still subtracted as entered. Rules and verbatim
  cites in `data/tax/<year>/time-card.json` (`timeCard`, read into `TaxTables.TimeCard`). `TimeCardCalculator` and its
  twin `time-card.js`, checked against `data/test-vectors/time-card.json` from `tools/test-vectors/time_card.py`;
  golden case 778.104's 30 hours then 50. Not modeled: state meal and rest break rules, state daily overtime (linked to
  the state overtime pages), paid breaks, shift premiums.
- `/no-tax-on-overtime-calculator`: the 2025 law's deduction for qualified overtime ("no tax on overtime calculator"
  14K, "overtime tax calculator" 6.2K, "overtime tax refund calculator" 3.1K and the "deduction" terms, nearly all
  difficulty under 5). `OvertimeDeductionCalculator` in Pay.Core and its twin `overtime-deduction.js`, checked against
  `data/test-vectors/overtime-deduction.json` from `tools/test-vectors/overtime_deduction.py`. Qualified overtime is
  entered, or worked out as rate × (FLSA multiple − 1) × overtime hours × weeks; the deduction follows Schedule 1-A
  Part III (cap, then $100 off per whole $1,000 of MAGI over the threshold; none if married filing separately). The
  saving is an estimate: MAGI less the standard deduction, through the year's rate table with and without it.
  Yearly return figures live in `income-tax.json` in each year's folder (`incomeTaxRates`, `standardDeduction`,
  `overtimeDeduction`), read by `AnnualTax`; `data/tax/2025/` holds only that file and its sources, for late and
  amended 2025 returns. The 2026 filing season (January-April 2027) is the main one. Update each January with the
  new revenue procedure; the deduction's amounts are fixed by statute through 2028 (26 U.S.C. 225(g)).

**1099 tax calculator (November 2026).** Keyword research (Ahrefs, US, November 11, 2026): "self employment tax
calculator" 8.4K a month, "1099 tax calculator" 7.3K, "self employed tax calculator" 5.9K, "self-employment tax
calculator" 2.8K, "1099 tax calculator with deductions" 1.3K, "1099 calculator" 1.2K, "quarterly tax calculator" 1K,
"1099 income tax calculator" 700 and "how much to set aside for taxes 1099" 300, nearly all difficulty under 25. One
page, `/1099-tax-calculator`, covers them: yearly 1099 income, business expenses and filing status in; self-employment
tax, income tax, the share of each payment to set aside and the quarterly payments with their due dates out.

- Engine: `ContractorTaxCalculator` in Pay.Core (`ContractorTax.cs`) and its twin `contractor-tax.js`, checked against
  `data/test-vectors/contractor-tax.json` from `tools/test-vectors/contractor_tax.py`, which transcribes the 2026 Form
  1040-ES (worksheets and rate schedules) separately. It follows the 1040-ES Estimated Tax Worksheet for one person's
  self-employment income and nothing else: net profit = income − expenses; self-employment tax from the shared
  `SelfEmploymentTax.Figure` (also used by the paycheck engine's 1099 mode, so both pages give the same SE tax), to the
  cent, half deducted; the standard deduction and rate tables from `income-tax.json` (`AnnualTax`); the QBI deduction by
  Form 8995 (the smaller of 20% of QBI and 20% of taxable income before it, at least $400 when QBI is $1,000 or more,
  199A(i)), where QBI is net profit less the deductible half of SE tax; 0.9% Additional Medicare Tax on net earnings
  over the filing-status threshold; quarterly payment = total ÷ 4, to the cent.
- Data: `data/tax/<year>/self-employment.json` (`qbiDeduction` with its Rev. Proc. thresholds and the 199A(i) minimum,
  `additionalMedicareTax` thresholds from Pub 505, `estimatedTaxPayments` due dates and the 90%/100%/110% rules from
  Form 1040-ES), read by `ContractorTaxData`; `fica.json`'s `selfEmployment.minimumNetEarnings` (Schedule SE line 4c:
  under $400 of net earnings, no SE tax), which the paycheck engine's 1099 mode now applies too.
- Not modeled: W-2 wages alongside 1099 income (they share the Social Security wage base and raise the income tax
  bracket), state and local tax, credits, itemized deductions, the self-employed health insurance and retirement
  deductions, losses, and the QBI deduction above the Form 8995 threshold (Form 8995-A's wage, property and
  service-business limits; the page leaves it at zero and says so). No IRS worked example with self-employment figures
  was found to use as a golden case; the reference checks Pub 505's $1,800 → $450 quarterly example and that each 1040-ES
  rate schedule row follows from the one before.
- Update each January with the new Form 1040-ES, Schedule SE, Pub 505, Form 8995 and revenue procedure; the 199A(i)
  $400 and $1,000 are inflation-adjusted after 2026.

**PTO page (November 2026).** `/pto-calculator`. Keyword research (Ahrefs, US, November 11, 2026): "pto calculator"
3.9K a month, "pto accrual calculator" 1.3K, "pto payout calculator" 500, "pto calculator hours to days" 300, "vacation
accrual calculator" 250, "pto accrual calculator based on hours worked" 150, all difficulty 0-3. One page covers them:
a yearly allowance in days or hours, or hours earned per hours worked; pay frequency; an optional balance, paychecks
ahead, cap and hourly rate; results in hours and days, and the balance's value. Federal law requires no paid vacation
(`federal.json`'s `paidLeave` cite, DOL Vacation Leave), so the policy is the reader's and the engine is arithmetic:
PTO a year ÷ paychecks a year (`payPeriods`, Pub 15-T), never rounded; the cap stops the balance; dollar values to the
cent. A payout's withholding quotes Publication 15 section 7 (`vacationPay`). `PtoCalculator` and its twin `pto.js`,
checked against `data/test-vectors/pto.json` from `tools/test-vectors/pto.py`; no official worked example exists. Not
modeled: time off taken, waiting periods, tenure tiers, rollover or use-it-or-lose-it rules, employer rounding, and
any state or local leave or payout law (the planner below models rollover and time off for its own 12 months).

**PTO time-off planner (November 2026).** A section of `/pto-calculator`, not its own page: Ahrefs (US, November 12,
2026) shows "pto planner" 150 a month, "maximize pto" 100, "pto optimizer" 70, "time off planner" 60, so the planner
rides on the 3.9K "pto calculator" page and makes it more useful than accrual-only competitors. The reader picks a
holiday preset (federal 11, federal + day after Thanksgiving, the big six, none), ticks or unticks holidays, adds up to
three of their own days, and enters a next payday, a carryover limit and a reserve; PTO per paycheck, balance, cap and
workday come from the calculator above. Holiday rules live in `data/tax/<year>/holidays.json` (section `holidays`): the
legal public holidays of 5 U.S.C. 6103(a) as rules (fixed date or nth weekday), OPM's weekend rule quoted (Saturday to
Friday, Sunday to Monday; the reader can turn it off), and employer days defined from other holidays or Easter, so they
carry no figures. The planner (`TimeOffPlanner` and its twin `pto-planner.js`, checked against
`data/test-vectors/pto-planner.json` from `tools/test-vectors/pto_planner.py`, which spells out the algorithm):
365 days from today; paydays add PTO up to the cap, December 31 cuts to the carryover; candidate breaks are runs bounded
by workdays, up to 16 days, holding a holiday and 1-9 PTO days, ranked by days off per PTO day; a greedy pass takes the
best affordable break first and may swap breaks for a longer one around them when it adds more days than PTO days; the
balance never drops below the reserve. Golden cases: OPM's published 2026 and 2027 holiday schedules. The server renders
the plan from the build date; the page replans from the visitor's date. Not modeled: non-Monday-to-Friday schedules,
blackout dates and approval, anniversary-year carryover, partial PTO days, and spending to avoid a forfeit when no
break is more days than PTO days (the page warns instead). Update each January with the folder: confirm 6103 and
OPM's page.

**Claude Code build order for Phase 1**

1. Create the repo by copying SumTakeoff's skeleton: solution, Razor Pages site, CI workflow, export tool, Static Web Apps config, and a CLAUDE.md adapted for pay and tax.
2. Move `PaycheckTaxCalculator`, `TaxTables`, `data/tax/2026.json`, `taxes.js` and the taxes test vectors into `Pay.Core`, keeping their tests green.
3. Split the tax data into the per-year folder and add source-key validation.
4. Extend the federal engine: W-4 Steps 3 and 4, pre-tax deductions, hourly and overtime gross pay, and the trace. Extend the Python reference and vectors first.
5. Mirror every change in JavaScript until both test suites pass on the same vectors.
6. Build the national page and the state page template driven by the state file, then add the 9 no-tax state pages to the `SiteCatalog`.
7. Write the methodology, sources, about and changelog pages.
8. Deploy, connect the domain, submit the sitemap to Google Search Console and track the state keywords in Ahrefs.
