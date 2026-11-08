using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The weighted overtime calculator, /weighted-overtime-calculator: one workweek at up to three pay rates plus a bonus,
/// with overtime on the weighted average (the regular rate), from the query string so any result can be shared as a
/// link. weighted-overtime-page.js builds the same input in the browser.
/// </summary>
public class WeightedOvertimeModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/weighted-overtime-calculator";

    /// <summary>How many rate rows the form offers.</summary>
    public const int RowCount = 3;

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Rate1 { get; set; } = "20";
    [BindProperty(SupportsGet = true)] public string Hours1 { get; set; } = "30";
    [BindProperty(SupportsGet = true)] public string Rate2 { get; set; } = "25";
    [BindProperty(SupportsGet = true)] public string Hours2 { get; set; } = "15";
    [BindProperty(SupportsGet = true)] public string? Rate3 { get; set; }
    [BindProperty(SupportsGet = true)] public string? Hours3 { get; set; }
    [BindProperty(SupportsGet = true)] public string? Bonus { get; set; }

    /// <summary>The rows as typed, for the form.</summary>
    public IReadOnlyList<(string? Rate, string? Hours)> Rows => [(Rate1, Hours1), (Rate2, Hours2), (Rate3, Hours3)];

    public WeightedOvertimeInput Input { get; private set; } = null!;
    public WeightedOvertimeResult Result { get; private set; } = null!;

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Input = new WeightedOvertimeInput(Rows.Select(r => new PayRateHours(Number(r.Rate), Number(r.Hours))).ToList(), Number(Bonus));
        Result = WeightedOvertimeCalculator.Calculate(Input, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public WeightedOvertimeResult Example(double otherPay, params (double Rate, double Hours)[] rows) =>
        WeightedOvertimeCalculator.Calculate(new WeightedOvertimeInput(rows.Select(r => new PayRateHours(r.Rate, r.Hours)).ToList(), otherPay), tables);

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["dol-overtime", "cfr-778-109", "cfr-778-115", "cfr-778-110", "dol-fs-23", "dol-fs-56a"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free weighted overtime calculator: enter each pay rate, its hours and any bonus to see your regular rate and the overtime you're owed for the week.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
