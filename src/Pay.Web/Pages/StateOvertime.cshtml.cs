using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// A state's daily overtime calculator, /{state}-overtime-calculator, for states whose rule is time and a half by the
/// day and the week with no double time (Alaska, Nevada, Colorado). One workweek's pay from the query string so any
/// result can be shared as a link; state-overtime-page.js builds the same input in the browser. California has its own
/// page (Pages/CaliforniaOvertime.cshtml) for double time and the seventh-day rule. Not found unless the catalog has
/// the page live and the year's data has a rule for its state without double time.
/// </summary>
public class StateOvertimeModel(TaxTables tables, TraceLabels labels) : PageModel
{
    /// <summary>The workweek's days, for the form's labels. These states have no seventh-day rule, so any start works.</summary>
    public static readonly IReadOnlyList<string> DayNames = ["Day 1", "Day 2", "Day 3", "Day 4", "Day 5", "Day 6", "Day 7"];

    /// <summary>Each state's starting example: an hourly rate and hours on each day that earn daily overtime.</summary>
    private static readonly IReadOnlyDictionary<string, (string Rate, string?[] Days)> Defaults = new Dictionary<string, (string, string?[])>
    {
        ["AK"] = ("20", ["10", "10", "10", "10", null, null, null]),
        ["NV"] = ("16.50", ["10", "10", "10", "10", null, null, null]),
        ["CO"] = ("22", ["14", "14", "14", null, null, null, null]),
    };

    /// <summary>The sources each page cites, in the order it cites them (the federal rule last).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> SourceKeysByState = new Dictionary<string, string[]>
    {
        ["AK"] = ["ak-wh-summary", "ak-23-10-060", "ak-8-aac-15-910", "dol-overtime"],
        ["NV"] = ["nrs-608", "nv-daily-ot-2026", "nv-ao-2025-05", "dol-overtime"],
        ["CO"] = ["co-comps-40", "dol-overtime"],
    };

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;
    public string StateCode { get; private set; } = "";
    public StateOvertimeRule Rule { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string? Rate { get; set; }
    [BindProperty(SupportsGet = true)] public string? D1 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D2 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D3 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D4 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D5 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D6 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D7 { get; set; }

    /// <summary>Each day's hours as typed, for the form.</summary>
    public IReadOnlyList<string?> Days => [D1, D2, D3, D4, D5, D6, D7];

    public StateOvertimeInput Input { get; private set; } = null!;
    public StateOvertimeResult Result { get; private set; } = null!;

    public IActionResult OnGet(string state)
    {
        if (SiteCatalog.FindByUrl($"/{state}-overtime-calculator") is not { IsLive: true, StateCode: { } code } page
            || !tables.StateOvertime.TryGetValue(code, out var rule) || rule.HasDoubleTime || !Defaults.ContainsKey(code))
        {
            return NotFound();
        }
        PageInfo = page;
        StateCode = code;
        Rule = rule;

        // A shared link names every field it uses; a bare URL gets the state's example.
        var query = Request.Query;
        if (!query.ContainsKey("rate") && !Enumerable.Range(1, 7).Any(i => query.ContainsKey($"d{i}")))
        {
            var (rate, days) = Defaults[code];
            Rate = rate;
            (D1, D2, D3, D4, D5, D6, D7) = (days[0], days[1], days[2], days[3], days[4], days[5], days[6]);
        }
        Input = new StateOvertimeInput(Number(Rate), Days.Select(Number).ToList());
        Result = StateOvertimeCalculator.Calculate(Input, Rule, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public StateOvertimeResult Example(double rate, params double[] days) =>
        StateOvertimeCalculator.Calculate(new StateOvertimeInput(rate, days), Rule, tables);

    public IReadOnlyList<string> SourceKeys => SourceKeysByState[StateCode];

    /// <summary>The hourly rate of the state's starting example, for the page's worked examples.</summary>
    public double ExampleRate => Number(Defaults[StateCode].Rate);

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>"Alaska Overtime Calculator 2026: daily and weekly overtime".</summary>
    public static string Title(StateOvertimeRule rule, int year) => $"{rule.Name} Overtime Calculator {year}: daily and weekly overtime";

    /// <summary>The meta description, under 160 characters for every state.</summary>
    public static string Description(StateOvertimeRule rule) =>
        $"Free {rule.Name} overtime calculator: enter your hours each day to see overtime after {NumberText.Format(rule.DailyOvertimeAfter, 2)} hours a day or {NumberText.Format(rule.WeeklyRegularHours, 2)} a week, and pay for the week.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
