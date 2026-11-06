using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The overtime calculator, /overtime-calculator: one workweek's pay at time and a half or double time, from the query
/// string so any result can be shared as a link. overtime-page.js builds the same input in the browser.
/// </summary>
public class OvertimeModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/overtime-calculator";

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Rate { get; set; } = "25";
    [BindProperty(SupportsGet = true)] public string Hours { get; set; } = "45";
    [BindProperty(SupportsGet = true)] public string Multiplier { get; set; } = "1.5";
    [BindProperty(SupportsGet = true)] public string Frequency { get; set; } = "biweekly";

    /// <summary>The multiples the form offers: the federal minimum, and double time.</summary>
    public static readonly IReadOnlyList<(string Value, string Label)> Multiples =
    [
        ("1.5", "Time and a half (1.5×)"),
        ("2", "Double time (2×)"),
    ];

    public OvertimeInput Input { get; private set; } = null!;
    public OvertimeResult Result { get; private set; } = null!;

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Multiplier = Multiples.Any(m => m.Value == Multiplier) ? Multiplier : Multiples[0].Value;
        Frequency = PaycheckPageModel.Frequencies.Any(f => f.Value == Frequency) ? Frequency : "biweekly";
        Input = new OvertimeInput(
            Number(Rate), Number(Hours), PaycheckPageModel.Frequencies.Single(f => f.Value == Frequency).Frequency, Number(Multiplier));
        Result = OvertimeCalculator.Calculate(Input, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public OvertimeResult Example(double rate, double hours, double? multiplier = null) =>
        OvertimeCalculator.Calculate(new OvertimeInput(rate, hours, PayFrequency.Weekly, multiplier), tables);

    /// <summary>The paycheck calculator with this hourly pay filled in, for take-home pay (it pays overtime at the federal multiple).</summary>
    public string TakeHomeLink => $"/?type=w2&basis=hourly&rate={Uri.EscapeDataString(Rate)}&hours={Uri.EscapeDataString(Hours)}&frequency={Frequency}";

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => new[] { "dol-overtime", "p15t" }.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free overtime calculator: enter your hourly rate and hours to see overtime pay at time and a half or double time, per week, paycheck and year.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
