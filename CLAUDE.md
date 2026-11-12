# SumTakeHome

Free paycheck calculators for every US state at sumtakehome.com, monetized with display ads. Owned by
F. W. Steward, LLC. Sister site to SumTakeoff (jconrey/sumtakeoff), built the same way: when in doubt, do
what SumTakeoff does.

The goal of every page: rank in Google for its paycheck search term, answer "what do I take home?" instantly,
and be visibly trustworthy. Pay and tax pages are "Your Money or Your Life" content to Google, so accuracy,
sources and freshness are ranking factors, not extras.

Read `docs/architecture.md` before starting work: it is the plan (phases, the Phase 1 build order, the tax
engine's calculation order, the tax-data model and the accuracy checks). It is the source of truth; when a
decision changes the plan, update that file in the same pull request.

## Commands

```bash
dotnet build SumTakeHome.slnx
dotnet test SumTakeHome.slnx                # C# engine vs data/test-vectors
npm test                                    # page JavaScript vs the same vectors
dotnet run --project src/Pay.Web            # http://localhost:5215
node tools/export-static.js <url> out       # static export (needs the site running)
python3 tools/test-vectors/federal.py > data/test-vectors/federal.json   # regenerate expected values
python3 tools/test-vectors/states.py > data/test-vectors/states.json     # state figures, transcribed separately
python3 tools/test-vectors/salary_to_hourly.py > data/test-vectors/salary-to-hourly.json
python3 tools/test-vectors/overtime.py > data/test-vectors/overtime.json # overtime calculator
python3 tools/test-vectors/overtime_deduction.py > data/test-vectors/overtime-deduction.json  # no tax on overtime
python3 tools/test-vectors/weighted_overtime.py > data/test-vectors/weighted-overtime.json  # weighted overtime
python3 tools/test-vectors/california_overtime.py > data/test-vectors/california-overtime.json  # California overtime
python3 tools/test-vectors/double_time.py > data/test-vectors/double-time.json  # double time
python3 tools/test-vectors/state_overtime.py > data/test-vectors/state-overtime.json  # Alaska, Nevada, Colorado overtime
python3 tools/test-vectors/time_card.py > data/test-vectors/time-card.json  # time card
python3 tools/test-vectors/contractor_tax.py > data/test-vectors/contractor-tax.json  # 1099 tax calculator
python3 tools/test-vectors/pto.py > data/test-vectors/pto.json  # PTO accrual
python3 tools/test-vectors/pto_planner.py > data/test-vectors/pto-planner.json  # PTO time-off planner
python3 tools/review/packet.py --pdf        # reviewer's packet into out/review-packet (needs the site running)
```

Node has no dependencies; never add an npm package without asking.

## Architecture

- `src/Pay.Core`: the tax engine. Pure C#, records in, records out, static `Calculate` methods. No web references.
- `src/Pay.Web`: ASP.NET Core Razor Pages. One page per calculator; state pages share one template driven by
  the state's data file. Rendered to static HTML at build time and hosted on Azure Static Web Apps, so
  **nothing may depend on server code at request time**, and no salary data is ever sent anywhere.
- `src/Pay.Web/wwwroot/js/calc/`: one vanilla ES module per calculator. No frameworks, no build step.
  `paycheck.js` is the JavaScript twin of the C# engine.
- `data/tax/<year>/`: the tax figures (`federal.json`, `fica.json`, later `states/` and `localities/`), each
  object naming its publication by a key in that year's `sources.json`. Embedded into Core, where `TaxData`
  validates them and merges them into one object that `TaxTables` reads and pages inline for the JS; the Node
  tests merge them the same way (`tests/js/tax-data.js`). See the tax-data model in `docs/architecture.md`.
- `data/test-vectors/<name>.json`: inputs and expected outputs, run by xUnit against C# and by Node against JS.
  Expected values come from an independent Python reference in `tools/test-vectors/`, which transcribes the
  publications separately, never from the output of the code under test.
- `src/Pay.Web/Site/SiteCatalog.cs`: every calculator. Drives the home page, related links and sitemap.xml.
  A page goes live by setting `IsLive: true`.

URLs are flat: `/{state}-paycheck-calculator`, `/{name}-calculator`, lowercase, no trailing slash, never
changed after launch. Each slug matches its main search term. Hourly and abbreviation searches ("TX paycheck
calculator") are covered by the page's toggle, title and FAQ, not by separate thin pages.

## Engine rules

- The C# engine and `paycheck.js` must give identical results on every vector; CI fails if they disagree.
- Round only where the official method rounds, with `RoundHalfUp` (same function in both languages).
- Every rate, bracket, limit and threshold is data with a source, never a constant in code.
- Calculation order and W-4 handling follow IRS Publication 15-T's percentage method (see `docs/architecture.md`).
- Golden cases: the IRS's and each state's own worked examples must match to the cent.

## Tax data rules

- Never type tax figures from memory. Every value comes from the official publication and names its source
  (title and URL) in the data file.
- Amounts are dollars and rates are decimals.
- Update every January from the new IRS Publication 15-T and Publication 15 and each state's notice:
  update the Python reference first, regenerate the vectors, then fix the code until both test suites pass.
- Pages show the tax year, a last-updated date and the sources.

## Page template (every calculator page, in this order)

1. H1 "<State> paycheck calculator" (or "<Name> calculator") matching the main search term, plus a one-line promise.
2. The calculator: salary/hourly toggle, pay frequency, filing status, W-4 inputs; live results as the user
   types, no submit button (a `<noscript>` submit only).
3. Results as line items: gross, federal, Social Security, Medicare, state, local, state programs, net;
   "Copy link to these numbers" (inputs live in the URL query string).
4. "Show the math": the engine's step-by-step trace.
5. "How <State> taxes your paycheck", generated from the state's data file, and a worked example computed by
   the code, never hand-typed.
6. Sources with links, the tax year and the last-updated date.
7. FAQ: 4-6 questions from the page's related searches.
8. Neighboring states and related tools.

Ad slots: `<partial name="_AdSlot" model="@("below-results")" />` and `"in-content"`. Never place an ad
between the inputs and the answer. Slots render nothing until `Ads:Enabled` is true.

## Accuracy and liability rules

- Every number on a page comes from code or the tax data; no hand-typed results.
- Results are labeled estimates; never claim a result is exact or that it is tax advice.
- Name what an estimate leaves out (year-to-date limits, deductions not entered, local taxes not modeled).

## SEO rules

- Title: "<State> Paycheck Calculator <year>: take-home pay after taxes" style, meta description under
  160 characters.
- Structured data: WebApplication + BreadcrumbList. No HowTo markup; don't rely on FAQ rich results.
- Each page needs its own worked example, "how this state taxes pay" and FAQ so template pages are not thin.

## Style

- System fonts only; no web fonts, no CSS frameworks. Tokens live at the top of `wwwroot/css/site.css`
  (copied from SumTakeoff; to be restyled for SumTakeHome).
- Works without JavaScript (server-rendered results) and without horizontal scrolling at 390px wide.
- Plain, specific copy for someone checking a job offer or a pay stub on their phone.

## Checks before a pull request

`dotnet build`, `dotnet test`, `npm test`, run the site, try the page at phone width (390px) and desktop, in
light and dark mode, and confirm no console errors and no horizontal scrolling.
