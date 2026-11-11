using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The salary to hourly calculator, /salary-to-hourly-calculator: one amount of pay (per hour, week, two weeks, half
/// month, month or year) as an hourly rate and per week, paycheck and year, from the query string so any result can be
/// shared as a link. salary-to-hourly-page.js builds the same input in the browser.
/// </summary>
public class SalaryToHourlyModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/salary-to-hourly-calculator";

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string? Amount { get; set; } = "60000";
    [BindProperty(SupportsGet = true)] public string? Per { get; set; } = "year";
    /// <summary>Starts at the federal overtime threshold, the 40-hour workweek (filled in from the data in OnGet).</summary>
    [BindProperty(SupportsGet = true)] public string? Hours { get; set; }
    [BindProperty(SupportsGet = true)] public string? Unpaid { get; set; }

    public SalaryToHourlyInput Input { get; private set; } = null!;
    public SalaryToHourlyResult Result { get; private set; } = null!;

    /// <summary>The choices for what the amount covers, in the order the page lists them.</summary>
    public static readonly (PayPer Per, string Label)[] Pers =
    [
        (PayPer.Year, "Per year"),
        (PayPer.Month, "Per month"),
        (PayPer.Semimonthly, "Twice a month"),
        (PayPer.Biweekly, "Every two weeks"),
        (PayPer.Week, "Per week"),
        (PayPer.Hour, "Per hour"),
    ];

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Hours ??= tables.OvertimeWeeklyHours.ToString(CultureInfo.InvariantCulture);
        var per = SalaryToHourlyCalculator.Parse(Per);
        Per = SalaryToHourlyCalculator.Key(per);
        Input = new SalaryToHourlyInput(Number(Amount), per, Number(Hours), Number(Unpaid));
        Result = SalaryToHourlyCalculator.Calculate(Input, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples, at the page's default hours unless given.</summary>
    public SalaryToHourlyResult Example(double amount, PayPer per, double? hoursPerWeek = null, double unpaidWeeks = 0) =>
        SalaryToHourlyCalculator.Calculate(
            new SalaryToHourlyInput(amount, per, hoursPerWeek ?? tables.OvertimeWeeklyHours, unpaidWeeks), tables);

    /// <summary>The paycheck calculator with this yearly pay filled in, for take-home pay.</summary>
    public static string PaycheckLink(double yearlyPay) =>
        "/?type=w2&basis=salary&salary=" + yearlyPay.ToString("0.##", CultureInfo.InvariantCulture) + "&per=year&frequency=biweekly";

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["cfr-778-113", "p15t", "dol-overtime"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free salary to hourly calculator: turn a yearly salary into an hourly rate, or an hourly wage into a salary, with weekly, biweekly and monthly pay.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
