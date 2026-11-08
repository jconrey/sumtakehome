using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The double time calculator, /double-time-calculator: the double-time rate for an hourly wage and pay for hours at
/// regular, time-and-a-half and double-time rates, from the query string so any result can be shared as a link.
/// double-time-page.js builds the same input in the browser.
/// </summary>
public class DoubleTimeModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/double-time-calculator";

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public StateOvertimeRule California => tables.StateOvertime[DoubleTimeCalculator.DoubleTimeState];
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Rate { get; set; } = "25";
    [BindProperty(SupportsGet = true)] public string? Regular { get; set; } = "40";
    [BindProperty(SupportsGet = true)] public string? Overtime { get; set; } = "8";
    [BindProperty(SupportsGet = true, Name = "double")] public string? DoubleHours { get; set; } = "4";

    public DoubleTimeInput Input { get; private set; } = null!;
    public DoubleTimeResult Result { get; private set; } = null!;

    /// <summary>The hourly rate as the engine read it, for the wording.</summary>
    public double RateValue => Math.Max(0, Input.Rate);

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Input = new DoubleTimeInput(Number(Rate), Number(Regular), Number(Overtime), Number(DoubleHours));
        Result = DoubleTimeCalculator.Calculate(Input, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public DoubleTimeResult Example(double rate, double regular = 0, double overtime = 0, double doubleTime = 0) =>
        DoubleTimeCalculator.Calculate(new DoubleTimeInput(rate, regular, overtime, doubleTime), tables);

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["dol-overtime-pay", "dol-overtime", "dir-overtime", "dlse-55"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free double time calculator: see your double time rate and pay for regular, time-and-a-half and double-time hours, and when the law requires it.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
