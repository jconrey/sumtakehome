"""Builds the review packet for the credentialed reviewer (docs/review-process.md, phase 1).

Everything in the packet is generated from the repo, never typed, so it can't disagree with the data:
  1. Data checklist: every value in data/tax/<year>/ with its cite and source, and a blank reviewer column.
  2. Scenarios: a chosen set of cases from data/test-vectors/federal.json (the independent Python reference's
     expected results, which both engines must match to the cent), with blank columns for the reviewer.
  3. Methods and choices: the engine behaviours to confirm, with their figures read from the data.
  4. The methodology page, printed from the running site.
  Appendix: the step-by-step trace of each scenario, worded from src/Pay.Web/Site/TraceLabels.json.

Writes out/review-packet/packet.md and packet.html (one printable file), and packet.pdf with --pdf when Edge or
Chrome is installed. Python standard library only.

Run (with the site running: dotnet run --project src/Pay.Web):
  python tools/review/packet.py [--year 2026] [--site http://localhost:5215] [--pdf]
"""
import argparse
import datetime
import html
import json
import re
import subprocess
import sys
import time
import urllib.request
from decimal import Decimal
from html.parser import HTMLParser
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PUBLIC_URL = "https://sumtakehome.com"

# The scenarios to hand the reviewer, by case name in data/test-vectors/federal.json: every live state, salary,
# yearly and hourly pay, each filing status and pay frequency, each W-4 step, each pre-tax deduction and
# contractors. Input-handling cases (blank or negative entries, which input wins) are left out. A name that no
# longer matches a case fails the run.
#
# CORE is the set we ask the reviewer to check in full: each filing status, each W-4 step, the three pre-tax
# deductions, overtime, an averaged hourly paycheck, Alaska and Washington, and one contractor. SPOT_CHECK repeats
# the same rules in other combinations (the no-tax states only change the state label), so the reviewer picks
# from it. Core cases come first, so they are S01 to S15.
CORE = [
    "W-2 $1,000 weekly single",
    "W-2 $2,500 semimonthly married",
    "W-2 $5,000 monthly head of household",
    "W-2 $4,000 weekly single (over both thresholds)",
    "W-2 $9,500 semimonthly married, Step 2 checked (32% bracket)",
    "W-2 $700 weekly single, Step 3 more than the tax",
    "W-2 $1,500 weekly married, Step 4(b) $25,000 (overtime and tips)",
    "W-2 $3,000 biweekly head of household, every W-4 step",
    "W-2 $2,500 semimonthly married, all three deductions",
    "W-2 $22.50/hour, 45 hours, biweekly single",
    "W-2 $15.75/hour, 25 hours, monthly head of household",
    "W-2 $2,500 semimonthly married, Alaska, 401(k) and section 125 (excluded from UI wages)",
    "W-2 $62,990 a year, biweekly single, Washington",
    "W-2 $2,500 semimonthly married, Washington, 401(k) and section 125 (premiums still on gross)",
    "1099 $80,000 a year, monthly single, Wyoming",
]
SPOT_CHECK = [
    "W-2 $1,000 weekly married",
    "W-2 $1,000 weekly head of household",
    "W-2 $60,000 monthly single (37% bracket)",
    "W-2 $1,000 weekly single, Step 2 checked",
    "W-2 $1,000 weekly single, Step 3 $2,200",
    "W-2 $900 weekly single, Step 4(a) $5,200",
    "W-2 $1,100 weekly single, Step 4(b) $5,200",
    "W-2 $1,000 weekly single, Step 4(c) $20",
    "W-2 $1,000 weekly single, 401(k) $100",
    "W-2 $1,000 weekly single, section 125 $50",
    "W-2 $1,000 weekly single, HSA $40",
    "W-2 $18/hour, 50 hours, semimonthly married",
    "W-2 $30/hour, 60 hours, biweekly married, with deductions and W-4",
    "W-2 $60,000 a year, biweekly single, Texas",
    "W-2 $22.50/hour, 45 hours, biweekly single, Florida",
    "W-2 $2,500 semimonthly married, Nevada, deductions and W-4",
    "W-2 $4,000 weekly single, New Hampshire",
    "W-2 $1,000 weekly head of household, South Dakota",
    "W-2 $5,000 monthly married, Tennessee",
    "W-2 $61,000 a year, biweekly single, Alaska",
    "W-2 $29.33/hour, 45 hours, weekly single, Alaska",
    "W-2 $17.13/hour, 40 hours, weekly single, Washington",
    "1099 $1,000 weekly married",
    "1099 $5,000 weekly single (SE Social Security capped)",
]
SCENARIOS = CORE + SPOT_CHECK

# Labels as the calculator shows them (src/Pay.Web/Pages/PaycheckPageModel.cs).
FREQUENCIES = {"weekly": "weekly", "biweekly": "every two weeks", "semimonthly": "twice a month", "monthly": "monthly"}
STATUSES = {"single": "Single or married filing separately", "married": "Married filing jointly",
            "headOfHousehold": "Head of household"}
DEDUCTIONS = {"k401": "401(k)", "hsa": "HSA", "section125": "Section 125 premiums"}


# ---------------------------------------------------------------------------------------------------------------
# Formatting

def dollars(x, cents=True):
    x = Decimal(str(x))
    if not cents and x == x.to_integral_value():
        return f"${x:,.0f}"
    return f"-${-x:,.2f}" if x < 0 else f"${x:,.2f}"


def percent(rate):
    p = (Decimal(str(rate)) * 100).normalize()
    return f"{p:f}%"


def raw(value):
    if isinstance(value, list):
        return "(none)" if not value else ", ".join(raw(v) for v in value)
    if isinstance(value, bool):
        return "true" if value else "false"
    return str(value)


class Link:
    def __init__(self, text, url):
        self.text, self.url = text, url


class Doc:
    """Builds the same content as Markdown and as HTML. A cell or paragraph is a str, a Link, or a list of
    them (a list in a table cell is one line each)."""

    def __init__(self):
        self.md, self.html = [], []

    @staticmethod
    def _md(v):
        if isinstance(v, Link):
            return f"[{v.text}]({v.url})"
        if isinstance(v, list):
            return "".join(Doc._md(x) for x in v)
        return str(v)

    @staticmethod
    def _html(v):
        if isinstance(v, Link):
            return f'<a href="{html.escape(v.url)}">{html.escape(v.text)}</a>'
        if isinstance(v, list):
            return "".join(Doc._html(x) for x in v)
        return html.escape(str(v))

    def h(self, level, text, anchor=None, page_break=False):
        self.md.append(f"{'#' * level} {text}\n")
        attrs = (f' id="{anchor}"' if anchor else "") + (' class="page-break"' if page_break else "")
        self.html.append(f"<h{level}{attrs}>{html.escape(text)}</h{level}>")

    def p(self, content, cls=None):
        self.md.append(self._md(content) + "\n")
        attrs = f' class="{cls}"' if cls else ""
        self.html.append(f"<p{attrs}>{self._html(content)}</p>")

    def ul(self, items):
        self.md.append("\n".join(f"- {self._md(i)}" for i in items) + "\n")
        self.html.append("<ul>" + "".join(f"<li>{self._html(i)}</li>" for i in items) + "</ul>")

    def table(self, headers, rows, cls=""):
        def md_cell(v):
            lines = v if isinstance(v, list) and all(isinstance(x, list) for x in v) else [v]
            return "<br>".join(self._md(x) for x in lines).replace("|", "\\|") or " "

        def html_cell(v):
            lines = v if isinstance(v, list) and all(isinstance(x, list) for x in v) else [v]
            return "<br>".join(self._html(x) for x in lines)

        self.md.append("| " + " | ".join(headers) + " |\n|" + "---|" * len(headers) + "\n"
                       + "\n".join("| " + " | ".join(md_cell(c) for c in r) + " |" for r in rows) + "\n")
        head = "".join(f"<th>{html.escape(h)}</th>" for h in headers)
        body = "".join("<tr>" + "".join(f"<td>{html_cell(c)}</td>" for c in r) + "</tr>" for r in rows)
        self.html.append(f'<table class="{cls}"><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table>')

    def raw(self, html_text, md_text):
        self.html.append(html_text)
        self.md.append(md_text + "\n")


def lines(*items):
    """A multi-line table cell: each item becomes a line."""
    return [i if isinstance(i, list) else [i] for i in items]


# ---------------------------------------------------------------------------------------------------------------
# Inputs

def load_year(year):
    folder = ROOT / "data" / "tax" / str(year)
    files = {p.relative_to(folder).as_posix(): json.loads(p.read_text(encoding="utf-8"))
             for p in sorted(folder.glob("*.json")) if p.name != "sources.json"}
    states = {p.relative_to(folder).as_posix(): json.loads(p.read_text(encoding="utf-8"))
              for p in sorted((folder / "states").glob("*.json"))}
    sources = json.loads((folder / "sources.json").read_text(encoding="utf-8"))
    if sources["taxYear"] != year:
        sys.exit(f"sources.json says taxYear {sources['taxYear']}, not {year}")
    return files, states, sources["sources"]


def git(*args):
    try:
        return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
    except (OSError, subprocess.CalledProcessError):
        return ""


def fetch_methodology(site):
    url = site.rstrip("/") + "/methodology"
    try:
        with urllib.request.urlopen(url, timeout=15) as r:
            page = r.read().decode("utf-8")
    except OSError as e:
        sys.exit(f"Couldn't fetch {url} ({e}). Start the site first: dotnet run --project src/Pay.Web")
    m = re.search(r'<article class="prose">(.*?)</article>', page, re.S)
    if not m:
        sys.exit(f"{url} has no <article class=\"prose\">; has the page layout changed?")
    # Links point at the public site, since the printout is read away from localhost.
    return url, re.sub(r'href="/', f'href="{PUBLIC_URL}/', m.group(1))


class TextFromHtml(HTMLParser):
    """Turns the methodology article into Markdown: headings, paragraphs, lists, tables and links."""

    def __init__(self):
        super().__init__()
        self.out, self.href, self.row, self.depth = [], None, None, 0

    def handle_starttag(self, tag, attrs):
        if tag in ("h1", "h2", "h3"):
            self.out.append("\n\n" + "#" * (int(tag[1]) + 1) + " ")
        elif tag == "p":
            self.out.append("\n\n")
        elif tag in ("ol", "ul"):
            self.depth += 1
        elif tag == "li":
            self.out.append("\n" + "  " * (self.depth - 1) + "- ")
        elif tag == "tr":
            self.row = []
        elif tag in ("td", "th") and self.row is not None:
            self.row.append("")
        elif tag == "a":
            self.href = dict(attrs).get("href")
            self._text("[")

    def handle_endtag(self, tag):
        if tag in ("ol", "ul"):
            self.depth -= 1
        elif tag == "table":
            self.out.append("\n\n" + "  " * self.depth)
        elif tag == "tr" and self.row is not None:
            self.out.append("\n    | " + " | ".join(c.strip() for c in self.row) + " |")
            self.row = None
        elif tag == "a":
            self._text(f"]({self.href})")

    def handle_data(self, data):
        self._text(re.sub(r"\s+", " ", data))

    def _text(self, s):
        if self.row is not None and self.row:
            self.row[-1] += s
        elif self.row is None:
            self.out.append(s)

    def markdown(self):
        text = re.sub(r"[ \t]+\n", "\n", "".join(self.out))
        return re.sub(r"\n{3,}", "\n\n", text).strip()


# ---------------------------------------------------------------------------------------------------------------
# 1. Data checklist

def checklist_rows(obj, path, source, cite, sources):
    """One row per value, with the nearest enclosing source and cite (a new source starts a new cite)."""
    if "source" in obj:
        source, cite = obj["source"], obj.get("cite")
    elif "cite" in obj:
        cite = obj["cite"]
    rows = []
    for key, value in obj.items():
        if key.startswith("_") or key in ("source", "cite", "id"):
            continue
        here = f"{path}.{key}" if path else key
        if isinstance(value, dict):
            rows += checklist_rows(value, here, source, cite, sources)
        elif isinstance(value, list) and value and all(isinstance(v, dict) for v in value):
            for i, item in enumerate(value):
                rows += checklist_rows(item, f"{here}[{item.get('id', i)}]", source, cite, sources)
        elif isinstance(value, list) and value and all(isinstance(v, list) for v in value):
            for row in value:  # a withholding schedule: [A at least, C tentative amount, D percentage]
                text = f"at least {dollars(row[0], False)}: {dollars(row[1], False)} plus {percent(row[2])} of the excess"
                rows.append((here, text, cite, source))
        else:
            rows.append((here, raw(value), cite, source))
    return rows


def source_cell(key, sources):
    s = sources.get(key)
    if s is None:
        return f"(unknown source {key})"
    return [Link(s["title"], s["url"]), f" ({s['publisher']}; checked {s['retrieved']})"]


def data_checklist(doc, year, files, states, sources):
    doc.h(2, "1. Data checklist", "data", page_break=True)
    doc.p(f"Every value in the {year} tax data, with the words of the publication it was taken from (\"Cite\") and "
          "the publication itself. Please mark each one OK, or describe the issue. Values are as stored: amounts "
          "are dollars and rates are decimals (0.062 is 6.2%).")
    blank = ""
    for name, data in list(files.items()) + list(states.items()):
        title = f"data/tax/{year}/{name}"
        if name.startswith("states/"):
            title += f" ({data['name']})"
        doc.h(3, title)
        # Consecutive values with the same cite and source share one table under it.
        groups = []
        for f, v, c, s in checklist_rows(data, "", None, None, sources):
            if not groups or groups[-1][0] != (c, s):
                groups.append(((c, s), []))
            groups[-1][1].append((f, v, blank))
        for (c, s), rows in groups:
            if s:
                doc.p(["Source: ", *source_cell(s, sources)] + ([f". Cite: \"{c}\""] if c else []), "cite")
            else:
                doc.p("The file's tax year.", "cite")
            doc.table(["Field", "Value", "Reviewer: OK / issue"], rows, "checklist")
    doc.h(3, f"data/tax/{year}/sources.json")
    doc.p("The publications themselves. Please confirm each is the right edition for the tax year.")
    doc.table(["Key", "Title", "Publisher", "URL", "Last checked", "Reviewer: OK / issue"],
              [(k, s["title"], s["publisher"], Link(s["url"], s["url"]), s["retrieved"], blank)
               for k, s in sources.items()], "checklist")


# ---------------------------------------------------------------------------------------------------------------
# 2. Scenarios

def describe_input(inp, states):
    worker = "W-2 employee" if inp["type"] == "w2" else "1099 contractor"
    how_often = FREQUENCIES[inp["frequency"]]
    if "hourly" in inp:
        h = inp["hourly"]
        pay = f"{dollars(h['rate'])} an hour, {h['hoursPerWeek']} hours a week, paid {how_often}"
    elif "annualPay" in inp:
        pay = f"{dollars(inp['annualPay'], False)} a year, paid {how_often}"
    else:
        pay = f"{dollars(inp['pay'])} a paycheck, paid {how_often}"
    state = next((s["name"] for s in states.values() if s["code"] == inp.get("state")), None)
    out = [worker, pay, STATUSES[inp["status"]], state or "No state chosen (national calculator)"]
    w4 = inp.get("w4", {})
    if w4 and inp["type"] == "w2":
        parts = (["Step 2 box checked"] if w4.get("step2") else []) + [
            f"Step {k[4:]} {dollars(w4[k], False)}" for k in ("step3", "step4a", "step4b", "step4c") if w4.get(k)]
        out.append("W-4: " + "; ".join(p.replace("Step 4a", "Step 4(a)").replace("Step 4b", "Step 4(b)")
                                       .replace("Step 4c", "Step 4(c)") for p in parts))
    if inp.get("pretax") and inp["type"] == "w2":
        out.append("Each paycheck: " + ", ".join(f"{DEDUCTIONS[k]} {dollars(v, False)}" for k, v in inp["pretax"].items()))
    return out


def describe_result(e, programs):
    if e["selfEmploymentTax"] is not None:
        return ["Pay " + dollars(e["grossPay"]), "Self-employment tax " + dollars(e["selfEmploymentTax"]),
                "Income tax estimate " + dollars(e["incomeTaxEstimate"]), "Set aside " + dollars(e["setAside"]),
                "Left after setting aside " + dollars(e["takeHome"])]
    out = ["Gross " + dollars(e["grossPay"]) + (f" (overtime {dollars(e['overtimePay'])})" if e["overtimePay"] else "")]
    if e["pretaxDeductions"]:
        out.append("Pre-tax deductions " + dollars(e["pretaxDeductions"]))
    out += ["Federal income tax " + dollars(e["incomeTax"]), "Social Security " + dollars(e["socialSecurity"]),
            "Medicare " + dollars(e["medicare"])]
    out += [f"{programs[p['id']]} {dollars(p['amount'])}" for p in e["programs"]]
    return out + ["Take-home " + dollars(e["takeHome"])]


def result_notes(e, programs):
    notes = []
    if e["overWageBase"]:
        notes.append("Yearly pay passes the Social Security wage base; shown as a note, not applied.")
    if e["overAdditionalMedicare"]:
        notes.append("Yearly pay passes the Additional Medicare threshold; shown as a note, not withheld.")
    notes += [f"Yearly {programs[p['id']]} wages pass its wage base; shown as a note, not applied."
              for p in e["programs"] if p["overWageBase"]]
    return notes


def scenarios(doc, cases, states):
    by_name = {c["name"]: c for c in cases}
    missing = [n for n in SCENARIOS if n not in by_name]
    if missing:
        sys.exit("SCENARIOS names cases that aren't in data/test-vectors/federal.json: " + "; ".join(missing))
    programs = {g["id"]: g["name"] for s in states.values() for g in s.get("programs", [])}
    chosen = [(f"S{i:02d}", by_name[n]) for i, n in enumerate(SCENARIOS, 1)]
    doc.h(2, "2. Scenarios", "scenarios", page_break=True)
    doc.p(f"{len(chosen)} paychecks covering every state on the site, salary, yearly and hourly pay, each filing "
          "status and pay frequency, each W-4 step, each pre-tax deduction and contractors. \"Our result\" is one "
          "paycheck as the site works it out, with no pay earlier in the year. The appendix shows each scenario "
          "step by step.")
    doc.p(f"Please check the {len(CORE)} core scenarios in full, in your payroll software or by hand, and write your "
          "result or note where it would differ and why. The others repeat the same rules in other combinations; "
          "spot-check as many as you think useful. Two notes: the contractor (1099) scenarios are self-employment "
          "tax plus an income tax estimate, which payroll software doesn't calculate, so please work them by hand; "
          "and hourly pay twice a month or monthly is an average paycheck (see 'Hourly pay and overtime' in section 3), so please "
          "check it as a method rather than against a real pay period.")
    def table(rows):
        doc.table(["#", "Inputs", "Our result (one paycheck)", "Your result", "Notes"],
                  [(sid, lines(*describe_input(c["input"], states)),
                    lines(*describe_result(c["expected"], programs), *result_notes(c["expected"], programs)), "", "")
                   for sid, c in rows], "scenarios")
    doc.h(3, f"Core: please check each (S01 to S{len(CORE):02d})")
    table(chosen[:len(CORE)])
    doc.h(3, f"Spot-check: as many as you think useful (S{len(CORE) + 1:02d} to S{len(chosen):02d})")
    table(chosen[len(CORE):])
    return chosen


# ---------------------------------------------------------------------------------------------------------------
# 3. Methods and choices

def methods(doc, files, states):
    fed, fica = files["federal.json"], files["fica.json"]
    std = fed["withholding"]["standard"]["line1g"]
    ss, med, se = fica["socialSecurity"], fica["medicare"], fica["selfEmployment"]
    ot, pre = fed["overtime"], fed["pretax"]
    lowers = lambda flag: "lowers" if flag else "doesn't lower"
    none_states = [s["name"] for s in states.values() if s["method"] == "none"]
    program_text = []
    for s in states.values():
        for g in s.get("programs", []):
            excl = [DEDUCTIONS[k] for k in g["wages"]["excludes"]]
            share = f" × the employee's {percent(g['employeeShare'])} share" if "employeeShare" in g else ""
            cap = f", up to {dollars(g['wageBase'], False)} of wages a year" if "wageBase" in g else ", no wage limit"
            wages = "wages less " + ", ".join(excl) if excl else "gross wages, with no pre-tax deduction left out"
            program_text.append(f"{g['name']} ({s['name']}): {percent(g['rate'])}{share} of {wages}{cap}.")
    hourly_notes = [f"{s['name']}: {s['hourlyNote']['text']}" for s in states.values() if "hourlyNote" in s]

    items = [
        ("Federal income tax withholding",
         f"IRS Publication 15-T ({fed['taxYear']}) percentage method, Worksheet 1A, "
         "for a Form W-4 from 2020 or later. Taxable wages for the paycheck × pay periods; plus Step 4(a) other "
         f"income; minus Step 4(b) deductions and the line 1g amount ({dollars(std['single'], False)} single or head of "
         f"household, {dollars(std['married'], False)} married filing jointly, zero when the Step 2 box is checked). "
         "The result goes through the annual percentage method schedule (the Step 2 checkbox schedule when the box "
         "is checked), is divided by pay periods, and Step 3 credits ÷ pay periods are taken off, not below zero."),
        ("Rounding",
         "The tax for the paycheck after Step 3 is rounded to the whole dollar (50 cents and over rounds up), then "
         "Step 4(c) extra withholding is added as entered, to the cent. Rounding before adding Step 4(c) is our "
         "choice. Social Security, Medicare and each state program are rounded to the cent per paycheck."),
        ("Pre-tax deductions",
         f"Per paycheck, capped at the pay. A 401(k) {lowers(pre['k401']['incomeTax'])} federal income tax and "
         f"{lowers(pre['k401']['socialSecurityMedicare'])} Social Security and Medicare. An HSA through a section 125 "
         f"plan {lowers(pre['hsa']['incomeTax'])} income tax and {lowers(pre['hsa']['socialSecurityMedicare'])} Social "
         f"Security and Medicare. Section 125 health premiums {lowers(pre['section125']['incomeTax'])} income tax and "
         f"{lowers(pre['section125']['socialSecurityMedicare'])} Social Security and Medicare."),
        ("Hourly pay and overtime",
         f"Worked out per workweek: hours over {ot['weeklyHoursThreshold']} are paid at {ot['multiplier']}× the rate "
         f"(federal Fair Labor Standards Act). Weekly pay × {fed['payPeriods']['weekly']} ÷ pay periods, rounded to the "
         "cent, so a twice-a-month or monthly hourly paycheck is an average. Contractors get no overtime."
         + (" State daily overtime isn't included; the page says so. " + " ".join(hourly_notes) if hourly_notes else "")),
        ("Social Security and Medicare",
         f"Social Security {percent(ss['rate'])} and Medicare {percent(med['rate'])} of the paycheck after the deductions "
         "that lower them. The calculator sees one paycheck, not pay so far this year, so the Social Security wage base "
         f"({dollars(ss['wageBase'], False)}) and Additional Medicare withholding ({percent(med['additionalRate'])} over "
         f"{dollars(med['additionalThreshold'], False)}) are shown as notes when the yearly pay passes them, not applied."),
        ("State income tax",
         "Zero for " + ", ".join(none_states) + ", each citing the state's own statement that it doesn't tax wages."),
        ("State payroll programs",
         "Employee-paid state insurance, W-2 employees only: the rate × the program's wages for the paycheck, to the "
         "cent. A program's yearly wage base is a note, like Social Security's. Programs come out of take-home pay "
         "but aren't counted as taxes. " + " ".join(program_text)),
        ("Contractors (1099)",
         f"Nothing withheld; the calculator shows what to set aside. Self-employment tax on {percent(se['netEarningsFactor'])} "
         f"of net earnings: {percent(se['socialSecurityRate'])} Social Security up to the {dollars(ss['wageBase'], False)} wage "
         f"base and {percent(se['medicareRate'])} Medicare. An income tax estimate on yearly net minus "
         f"{percent(se['deductibleShare'])} of the self-employment tax and the line 1g amount, through the same "
         "standard schedules, per paycheck to the cent. No qualified business income deduction and no Additional "
         "Medicare. W-4 entries and payroll deductions don't apply."),
        ("Overtime and tips under the 2025 law (P.L. 119-21)",
         "Withholding doesn't treat overtime or tips differently: Worksheet 1A has no line for them and they stay "
         "subject to Social Security and Medicare. The new deductions reach withholding only when the employee enters "
         "them in W-4 Step 4(b)."),
        ("What an estimate leaves out",
         "Pay so far this year; local taxes; deductions not entered (Roth contributions, union dues, garnishments); "
         "bonuses and other supplemental pay; states' own overtime rules; for contractors, the qualified business "
         "income deduction."),
    ]
    doc.h(2, "3. Methods and choices", "methods", page_break=True)
    doc.p("How the calculator works, in payroll terms. Please say whether each is how you would do it for an "
          "employee's regular paycheck, and comment where it isn't.")
    doc.table(["#", "Behaviour", "How the calculator does it", "Agree? Yes / No", "Comment"],
              [(f"M{i:02d}", t, d, "", "") for i, (t, d) in enumerate(items, 1)], "methods")


# ---------------------------------------------------------------------------------------------------------------
# Appendix: traces

def traces(doc, chosen, sources):
    labels = json.loads((ROOT / "src" / "Pay.Web" / "Site" / "TraceLabels.json").read_text(encoding="utf-8"))["steps"]
    doc.h(2, "Appendix: each scenario step by step", "traces", page_break=True)
    doc.p("The same steps \"Show the math\" lists on the site, in order. Amounts are unrounded unless the step "
          "itself rounds.")
    for sid, c in chosen:
        doc.h(3, f"{sid}. {c['name']}")
        rows = []
        for s in c["expected"]["trace"]:
            label = labels[s["id"]]
            amount = percent(s["amount"]) if label["format"] == "percent" else dollars(round(s["amount"], 4))
            src = sources[s["source"]]["title"] if s["source"] in sources else ""
            rows.append((label["label"], label["formula"], amount, src))
        doc.table(["Step", "How", "Amount", "Source"], rows, "trace")


# ---------------------------------------------------------------------------------------------------------------

CSS = """
:root { color-scheme: light; }
body { font: 10pt/1.4 system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; color: #111; background: #fff;
       max-width: 11in; margin: 0 auto; padding: 0.4in; }
h1 { font-size: 18pt; margin: 0 0 0.2em; } h2 { font-size: 14pt; margin-top: 1.5em; } h3 { font-size: 11pt; margin-top: 1.4em; }
table { border-collapse: collapse; width: 100%; margin: 0.5em 0 1em; page-break-inside: auto; }
tr { page-break-inside: avoid; } thead { display: table-header-group; }
th, td { border: 1px solid #999; padding: 3px 5px; vertical-align: top; text-align: left; }
th { background: #eee; }
a { color: #0645ad; word-break: break-word; }
.checklist td:first-child { width: 35%; } .checklist td:last-child { width: 30%; }
.cite { font-size: 9pt; margin: 1em 0 0.2em; }
.scenarios td:nth-child(4) { min-width: 2in; } .scenarios td:nth-child(5) { min-width: 1.4in; }
.methods td:nth-child(4) { min-width: 0.8in; } .methods td:nth-child(5) { min-width: 2in; }
.trace td:nth-child(3) { white-space: nowrap; text-align: right; } .trace { font-size: 9pt; }
.meta { color: #444; } .warning { color: #a00; font-weight: bold; }
.methodology { border: 1px solid #999; padding: 0 0.2in; }
@page { size: letter landscape; margin: 0.5in; }
@media print { body { padding: 0; max-width: none; } .page-break { page-break-before: always; } }
"""


def find_browser():
    for p in (r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
              r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
              r"C:\Program Files\Google\Chrome\Application\chrome.exe",
              "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
              "/usr/bin/google-chrome", "/usr/bin/chromium"):
        if Path(p).exists():
            return p
    return None


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--year", type=int, default=2026)
    ap.add_argument("--site", default="http://localhost:5215", help="the running site, for the methodology page")
    ap.add_argument("--out", default=str(ROOT / "out" / "review-packet"))
    ap.add_argument("--pdf", action="store_true", help="also print packet.pdf with Edge or Chrome, if installed")
    args = ap.parse_args()

    files, states, sources = load_year(args.year)
    cases = json.loads((ROOT / "data" / "test-vectors" / "federal.json").read_text(encoding="utf-8"))["cases"]
    methodology_url, methodology_html = fetch_methodology(args.site)
    commit, dirty = git("rev-parse", "--short", "HEAD"), git("status", "--porcelain")
    today = datetime.date.today().isoformat()

    doc = Doc()
    title = f"SumTakeHome {args.year} tax data review packet"
    doc.h(1, title)
    doc.p(f"Generated {today} from commit {commit or 'unknown'} of the SumTakeHome repository. Tax year {args.year}.",
          "meta")
    if dirty:
        doc.p("Built from a working tree with uncommitted changes: don't send this copy.", "warning")
    doc.p("SumTakeHome (sumtakehome.com, a brand of F. W. Steward, LLC) publishes free paycheck calculators. "
          "Everything in this packet is generated from the site's tax data and test files at the commit above, so "
          "it matches what the site shows.")
    doc.ul([
        [Link("1. Data checklist", "#data"), ": every figure, with the publication it came from."],
        [Link("2. Scenarios", "#scenarios"), f": example paychecks to check, {len(CORE)} in full and the rest by spot-check."],
        [Link("3. Methods and choices", "#methods"), ": how the calculator works, to confirm or correct."],
        [Link("4. Methodology page", "#methodology"), ": the explanation readers see, as published."],
        [Link("Appendix", "#traces"), ": each scenario step by step."],
    ])
    data_checklist(doc, args.year, files, states, sources)
    chosen = scenarios(doc, cases, states)
    methods(doc, files, states)
    doc.h(2, "4. Methodology page", "methodology", page_break=True)
    doc.p(["The page readers see at ", Link(f"{PUBLIC_URL}/methodology", f"{PUBLIC_URL}/methodology"),
           f", printed from {methodology_url} on {today}. Please mark anything inaccurate or misleading."])
    parser = TextFromHtml()
    parser.feed(methodology_html)
    doc.raw(f'<div class="methodology">{methodology_html}</div>',
            "\n".join("> " + line if line else ">" for line in parser.markdown().splitlines()))
    traces(doc, chosen, sources)

    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    (out / "packet.md").write_text("\n".join(doc.md), encoding="utf-8")
    page = (f'<!doctype html>\n<html lang="en"><head><meta charset="utf-8">'
            f'<meta name="viewport" content="width=device-width, initial-scale=1"><title>{html.escape(title)}</title>'
            f"<style>{CSS}</style></head><body>\n" + "\n".join(doc.html) + "\n</body></html>\n")
    (out / "packet.html").write_text(page, encoding="utf-8")
    print(f"Wrote {out / 'packet.md'} and {out / 'packet.html'} ({len(chosen)} scenarios)")
    if dirty:
        print("Warning: uncommitted changes in the working tree; commit before sending.", file=sys.stderr)

    if args.pdf:
        browser = find_browser()
        if browser is None:
            print("No Edge or Chrome found; skipped packet.pdf (print packet.html from a browser instead).")
            return
        pdf = out / "packet.pdf"
        pdf.unlink(missing_ok=True)
        subprocess.run([browser, "--headless", "--disable-gpu", "--no-pdf-header-footer",
                        f"--print-to-pdf={pdf}", (out / "packet.html").resolve().as_uri()],
                       check=True, capture_output=True)
        for _ in range(60):  # the browser can return before the file is written
            if pdf.exists() and pdf.stat().st_size > 0:
                print(f"Wrote {pdf}")
                return
            time.sleep(0.5)
        print("The browser didn't write packet.pdf; print packet.html from a browser instead.", file=sys.stderr)


if __name__ == "__main__":
    main()
