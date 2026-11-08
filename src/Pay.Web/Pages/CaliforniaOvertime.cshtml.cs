using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The California overtime calculator, /california-overtime-calculator: one workweek's pay under California's daily
/// overtime, double time and seventh-day rules, from the query string so any result can be shared as a link.
/// state-overtime-page.js builds the same input in the browser.
/// </summary>
public class CaliforniaOvertimeModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/california-overtime-calculator";
    public const string StateCode = "CA";

    /// <summary>The workweek's days in the Labor Commissioner's default order, Sunday to Saturday (DLSE Manual 48.1.3.1).</summary>
    public static readonly IReadOnlyList<string> DayNames = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public StateOvertimeRule Rule => tables.StateOvertime[StateCode];
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Rate { get; set; } = "25";
    [BindProperty(SupportsGet = true)] public string? D1 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D2 { get; set; } = "10";
    [BindProperty(SupportsGet = true)] public string? D3 { get; set; } = "10";
    [BindProperty(SupportsGet = true)] public string? D4 { get; set; } = "10";
    [BindProperty(SupportsGet = true)] public string? D5 { get; set; } = "10";
    [BindProperty(SupportsGet = true)] public string? D6 { get; set; }
    [BindProperty(SupportsGet = true)] public string? D7 { get; set; }

    /// <summary>Each day's hours as typed, for the form.</summary>
    public IReadOnlyList<string?> Days => [D1, D2, D3, D4, D5, D6, D7];

    public StateOvertimeInput Input { get; private set; } = null!;
    public StateOvertimeResult Result { get; private set; } = null!;

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Input = new StateOvertimeInput(Number(Rate), Days.Select(Number).ToList());
        Result = StateOvertimeCalculator.Calculate(Input, Rule, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public StateOvertimeResult Example(double rate, params double[] days) =>
        StateOvertimeCalculator.Calculate(new StateOvertimeInput(rate, days), Rule, tables);

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["dir-overtime", "dlse-55", "dlse-manual", "dol-overtime"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free California overtime calculator: enter your hours each day to see daily overtime, double time and seventh-day pay for the week.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
