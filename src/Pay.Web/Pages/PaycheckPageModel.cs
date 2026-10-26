using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// What every paycheck calculator page shares: the form's fields (from the query string, so any result can be shared as
/// a link), the engine input they make, and the result. The national page has no state; a state page passes its state's
/// rules. Rendered by Shared/_PaycheckCalculator.cshtml; paycheck-page.js builds the same input in the browser.
/// </summary>
public abstract class PaycheckPageModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;

    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "w2";
    [BindProperty(SupportsGet = true)] public string Basis { get; set; } = "salary";
    [BindProperty(SupportsGet = true)] public string Salary { get; set; } = "60000";
    [BindProperty(SupportsGet = true)] public string Per { get; set; } = "year";
    [BindProperty(SupportsGet = true)] public string Rate { get; set; } = "25";
    [BindProperty(SupportsGet = true)] public string Hours { get; set; } = "40";
    [BindProperty(SupportsGet = true)] public string Frequency { get; set; } = "biweekly";
    [BindProperty(SupportsGet = true)] public string Status { get; set; } = "single";
    [BindProperty(SupportsGet = true)] public string? Step2 { get; set; }
    [BindProperty(SupportsGet = true)] public string? Step3 { get; set; }
    [BindProperty(SupportsGet = true)] public string? Step4a { get; set; }
    [BindProperty(SupportsGet = true)] public string? Step4b { get; set; }
    [BindProperty(SupportsGet = true)] public string? Step4c { get; set; }
    [BindProperty(SupportsGet = true)] public string? K401 { get; set; }
    [BindProperty(SupportsGet = true)] public string? Hsa { get; set; }
    [BindProperty(SupportsGet = true)] public string? Section125 { get; set; }

    public static readonly IReadOnlyList<(string Value, PayFrequency Frequency, string Label)> Frequencies =
    [
        ("weekly", PayFrequency.Weekly, "Weekly"),
        ("biweekly", PayFrequency.Biweekly, "Every two weeks (biweekly)"),
        ("semimonthly", PayFrequency.Semimonthly, "Twice a month (semimonthly)"),
        ("monthly", PayFrequency.Monthly, "Monthly"),
    ];

    public static readonly IReadOnlyList<(string Value, FilingStatus Status, string Label)> Statuses =
    [
        ("single", FilingStatus.Single, "Single or married filing separately"),
        ("married", FilingStatus.MarriedJointly, "Married filing jointly"),
        ("headOfHousehold", FilingStatus.HeadOfHousehold, "Head of household"),
    ];

    /// <summary>The page's state; null on the national page.</summary>
    public StateRules? State { get; private set; }
    public PaycheckInput Input { get; private set; } = null!;
    public PaycheckResult Result { get; private set; } = null!;

    public bool Is1099 => Type == "1099";
    public bool IsHourly => Basis == "hourly";
    public bool IsStep2Checked => Step2 is "1" or "on" or "true";
    /// <summary>Opens the W-4 and deductions panel when a shared link uses it.</summary>
    public bool HasAdjustments => IsStep2Checked || new[] { Step3, Step4a, Step4b, Step4c, K401, Hsa, Section125 }.Any(v => Number(v) > 0);

    /// <summary>Cleans the bound fields and works out the result, for the given state (null: federal only).</summary>
    protected void Calculate(StateRules? state)
    {
        State = state;
        Type = Type == "1099" ? "1099" : "w2";
        Basis = Basis == "hourly" ? "hourly" : "salary";
        Per = Per == "paycheck" ? "paycheck" : "year";
        Frequency = Frequencies.Any(f => f.Value == Frequency) ? Frequency : "biweekly";
        Status = Statuses.Any(s => s.Value == Status) ? Status : "single";

        Input = new PaycheckInput(
            Is1099 ? WorkerType.Contractor1099 : WorkerType.W2,
            Per == "paycheck" ? Number(Salary) : 0,
            Frequencies.Single(f => f.Value == Frequency).Frequency,
            Statuses.Single(s => s.Value == Status).Status,
            new W4(IsStep2Checked, Number(Step3), Number(Step4a), Number(Step4b), Number(Step4c)),
            new PretaxDeductions(Number(K401), Number(Hsa), Number(Section125)),
            IsHourly ? new HourlyPay(Number(Rate), Number(Hours)) : null,
            !IsHourly && Per == "year" ? Number(Salary) : null,
            state?.Code);
        Result = PaycheckTaxCalculator.Calculate(Input, tables);
    }

    /// <summary>Another result for the page's own examples, with the page's state.</summary>
    public PaycheckResult Example(PaycheckInput input) => PaycheckTaxCalculator.Calculate(input with { State = State?.Code }, tables);

    /// <summary>The newest date the year's figures were checked against their sources: the page's last-updated date.</summary>
    public DateOnly LastUpdated => tables.Sources.Values.Max(s => s.Retrieved);

    /// <summary>What a form field holds: blank or non-numeric is zero; the engine treats negatives as zero.</summary>
    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
