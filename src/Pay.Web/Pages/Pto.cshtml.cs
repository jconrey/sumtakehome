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

    // The time-off planner's own entries; it reuses the workday, frequency, balance and cap above.
    [BindProperty(SupportsGet = true)] public string? Payday { get; set; }
    [BindProperty(SupportsGet = true)] public string? Carry { get; set; }
    [BindProperty(SupportsGet = true)] public string? Keep { get; set; }
    [BindProperty(SupportsGet = true)] public string Preset { get; set; } = "federal";

    public PtoInput Input { get; private set; } = null!;
    public PtoResult Result { get; private set; } = null!;
    public PlannerInput PlanInput { get; private set; } = null!;
    public PlannerResult Plan { get; private set; } = null!;

    /// <summary>The holidays ticked: from h (comma lists or repeated, as the URL or the form sends them) or the preset.</summary>
    public IReadOnlySet<string> HolidayKeys { get; private set; } = new HashSet<string>();

    /// <summary>Up to <see cref="CustomSlots"/> custom days off, as typed (yyyy-MM-dd).</summary>
    public IReadOnlyList<string> Custom { get; private set; } = [];

    public const int CustomSlots = 3;

    /// <summary>The planner's first day: the day the page was rendered. pto-page.js replans from the visitor's today.</summary>
    public DateOnly Today { get; private set; }

    public bool PerHour => Method == "hours";

    /// <summary>Weekend holidays move to Friday or Monday in the plan.</summary>
    public bool MoveWeekend => PlanInput.MoveWeekend;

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

        var rules = tables.Holidays;
        Preset = rules.Presets.Any(p => p.Key == Preset) ? Preset : "federal";
        var known = rules.All.Select(r => r.Key).ToHashSet();
        HolidayKeys = Request.Query.ContainsKey("h")
            ? Request.Query["h"].SelectMany(v => (v ?? "").Split(',')).Where(known.Contains).ToHashSet()
            : rules.Presets.Single(p => p.Key == Preset).Holidays.ToHashSet();
        // The form sends wk=none always and wk=move when the box is ticked; a link without wk moves weekend holidays.
        var wk = Request.Query["wk"];
        var move = wk.Count == 0 || wk.Contains("move");
        Custom = Request.Query["add"].Select(v => v ?? "").Where(v => TimeOffPlanner.ParseDate(v) is not null).Take(CustomSlots).ToList();
        Today = DateOnly.FromDateTime(DateTime.Now);
        PlanInput = new PlannerInput(Today, HolidayKeys.ToList(), Custom.Select(c => TimeOffPlanner.ParseDate(c)!.Value).ToList(), move,
            Result.PerPaycheck, Input.Frequency, TimeOffPlanner.ParseDate(Payday), Input.Balance, Input.Cap, Input.HoursPerDay,
            double.TryParse(Carry, NumberStyles.Float, CultureInfo.InvariantCulture, out var carry) && double.IsFinite(carry) ? carry : null,
            Number(Keep));
        Plan = TimeOffPlanner.Calculate(PlanInput, rules);
        return Page();
    }

    /// <summary>A yearly allowance in days, for the page's own examples.</summary>
    public PtoResult YearExample(double days, double hoursPerDay, PayFrequency frequency, double balance = 0, double cap = 0,
        double paychecks = 0, double rate = 0) =>
        PtoCalculator.Calculate(new PtoInput(PtoMethod.PerYear, days, true, hoursPerDay, 0, 0, 0, frequency, balance, cap, paychecks, rate), tables);

    /// <summary>An accrual per hour worked, for the page's own examples.</summary>
    public PtoResult HoursExample(double earn, double per, double hoursPerWeek, double hoursPerDay, PayFrequency frequency) =>
        PtoCalculator.Calculate(new PtoInput(PtoMethod.PerHourWorked, 0, false, hoursPerDay, earn, per, hoursPerWeek, frequency, 0, 0, 0, 0), tables);

    /// <summary>The year the page's planner example covers: next year from October on, when people plan it.</summary>
    public int ExampleYear => Today.Month >= 10 ? Today.Year + 1 : Today.Year;

    /// <summary>
    /// The best breaks in a calendar year for a preset's holidays, for the page's own example: nothing saved or earned,
    /// so the plan is empty and the ranked breaks are all ideas, best first.
    /// </summary>
    public PlannerResult PlanExample(int year, string preset = "federal") =>
        TimeOffPlanner.Calculate(new PlannerInput(new DateOnly(year, 1, 1),
            tables.Holidays.Presets.Single(p => p.Key == preset).Holidays, [], true, 0, PayFrequency.Biweekly, null, 0, 0, 8, null, 0),
            tables.Holidays);

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["dol-vacation-leave", "p15t", "p15", "usc-6103", "opm-holidays"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free PTO accrual calculator: the PTO you earn each paycheck and each year, your balance later, what it's worth, and the best days to take off around holidays.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
