using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The 1099 tax calculator, /1099-tax-calculator: the year's self-employment tax, federal income tax and quarterly
/// estimated payments on 1099 income, from the query string so any result can be shared as a link.
/// contractor-tax-page.js builds the same input in the browser.
/// </summary>
public class ContractorTaxModel(ContractorTaxData data, TraceLabels labels) : PageModel
{
    public const string PagePath = "/1099-tax-calculator";

    public ContractorTaxData Data => data;
    public TaxTables Tables => data.Tables;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Status { get; set; } = "single";
    [BindProperty(SupportsGet = true)] public string Income { get; set; } = "60000";
    [BindProperty(SupportsGet = true)] public string Expenses { get; set; } = "5000";

    public static readonly IReadOnlyList<(string Value, ReturnStatus Status, string Label)> Statuses = OvertimeDeductionModel.Statuses;

    public ContractorTaxResult Result { get; private set; } = null!;

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        Status = Statuses.Any(s => s.Value == Status) ? Status : "single";
        Result = ContractorTaxCalculator.Calculate(
            new ContractorTaxInput(Statuses.Single(s => s.Value == Status).Status, Number(Income), Number(Expenses)), data);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public ContractorTaxResult Example(ReturnStatus status, double income, double expenses = 0) =>
        ContractorTaxCalculator.Calculate(new ContractorTaxInput(status, income, expenses), data);

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => Tables.Sources[k].Retrieved);

    /// <summary>Every source the page's figures come from.</summary>
    public IReadOnlyList<string> SourceKeys =>
    [
        "tc554", "sch-se-2026", "p15", Data.Annual.RatesSource, Data.Annual.StandardDeductionSource, "f8995", "i8995", "irc-199a",
        "p505-2026", "f1040es-2026", "estimated",
    ];

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free 1099 tax calculator for 2026: self-employment tax, federal income tax and quarterly estimated payments on 1099 income after business expenses.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
