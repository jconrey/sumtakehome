using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The PTO calculator, /pto-calculator: paid time off earned per paycheck and per year, from a yearly allowance or an
/// accrual per hour worked, the balance after so many paychecks with an optional cap, and its value at an hourly rate,
/// from the query string so any result can be shared as a link. pto-page.js builds the same input in the browser.
/// </summary>
public class PtoModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/pto-calculator";

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Method { get; set; } = "year";
    [BindProperty(SupportsGet = true)] public string? Amount { get; set; } = "15";
    [BindProperty(SupportsGet = true)] public string Unit { get; set; } = "days";
    [BindProperty(SupportsGet = true)] public string? Day { get; set; } = "8";
    [BindProperty(SupportsGet = true)] public string? Earn { get; set; } = "1";
    [BindProperty(SupportsGet = true)] public string? Per { get; set; } = "30";
    [BindProperty(SupportsGet = true)] public string? Week { get; set; } = "40";
    [BindProperty(SupportsGet = true)] public string Frequency { get; set; } = "biweekly";
    [BindProperty(SupportsGet = true)] public string? Balance { get; set; }
    [BindProperty(SupportsGet = true)] public string? Cap { get; set; }
    [BindProperty(SupportsGet = true)] public string? Paychecks { get; set; }
    [BindProperty(SupportsGet = true)] public string? Rate { get; set; }

    public PtoInput Input { get; private set; } = null!;
    public PtoResult Result { get; private set; } = null!;

    public bool PerHour => Method == "hours";

    /// <summary>The hourly rate as the engine read it, for the wording.</summary>
    public double RateValue => Units.NonNegative(Input.Rate);

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Method = Method == "hours" ? "hours" : "year";
        Unit = Unit == "hours" ? "hours" : "days";
        Frequency = PaycheckPageModel.Frequencies.Any(f => f.Value == Frequency) ? Frequency : "biweekly";
        Input = new PtoInput(PerHour ? PtoMethod.PerHourWorked : PtoMethod.PerYear, Number(Amount), Unit == "days",
            Number(Day), Number(Earn), Number(Per), Number(Week),
            PaycheckPageModel.Frequencies.Single(f => f.Value == Frequency).Frequency,
            Number(Balance), Number(Cap), Number(Paychecks), Number(Rate));
        Result = PtoCalculator.Calculate(Input, tables);
        return Page();
    }

    /// <summary>A yearly allowance in days, for the page's own examples.</summary>
    public PtoResult YearExample(double days, double hoursPerDay, PayFrequency frequency, double balance = 0, double cap = 0,
        double paychecks = 0, double rate = 0) =>
        PtoCalculator.Calculate(new PtoInput(PtoMethod.PerYear, days, true, hoursPerDay, 0, 0, 0, frequency, balance, cap, paychecks, rate), tables);

    /// <summary>An accrual per hour worked, for the page's own examples.</summary>
    public PtoResult HoursExample(double earn, double per, double hoursPerWeek, double hoursPerDay, PayFrequency frequency) =>
        PtoCalculator.Calculate(new PtoInput(PtoMethod.PerHourWorked, 0, false, hoursPerDay, earn, per, hoursPerWeek, frequency, 0, 0, 0, 0), tables);

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["dol-vacation-leave", "p15t", "p15"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free PTO accrual calculator: the paid time off you earn each paycheck and each year, in hours or days, your balance later, and what it's worth.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
