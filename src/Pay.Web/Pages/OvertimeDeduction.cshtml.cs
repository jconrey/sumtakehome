using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The no-tax-on-overtime calculator, /no-tax-on-overtime-calculator: the qualified overtime deduction for a 2025 or 2026
/// return and the federal income tax it saves, from the query string so any result can be shared as a link.
/// overtime-deduction-page.js builds the same input in the browser.
/// </summary>
public class OvertimeDeductionModel(TaxTables tables, IReadOnlyDictionary<int, AnnualTax> years, TraceLabels labels) : PageModel
{
    public const string PagePath = "/no-tax-on-overtime-calculator";

    public TaxTables Tables => tables;
    public IReadOnlyDictionary<int, AnnualTax> Years => years;
    public TraceLabels Labels => labels;
    public CalculatorPage PageInfo { get; private set; } = null!;

    [BindProperty(SupportsGet = true)] public string Year { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string Status { get; set; } = "single";
    [BindProperty(SupportsGet = true)] public string Basis { get; set; } = "hours";
    [BindProperty(SupportsGet = true)] public string Rate { get; set; } = "25";
    [BindProperty(SupportsGet = true)] public string Hours { get; set; } = "5";
    [BindProperty(SupportsGet = true)] public string Weeks { get; set; } = "52";
    [BindProperty(SupportsGet = true)] public string? Known { get; set; }
    [BindProperty(SupportsGet = true)] public string Magi { get; set; } = "70000";

    public static readonly IReadOnlyList<(string Value, ReturnStatus Status, string Label)> Statuses =
    [
        ("single", ReturnStatus.Single, "Single"),
        ("married", ReturnStatus.MarriedJointly, "Married filing jointly"),
        ("headOfHousehold", ReturnStatus.HeadOfHousehold, "Head of household"),
        ("marriedSeparately", ReturnStatus.MarriedSeparately, "Married filing separately"),
    ];

    public bool KnowsAmount => Basis == "known";
    public int NewestYear => years.Keys.Max();
    public OvertimeDeductionInput Input { get; private set; } = null!;
    public OvertimeDeductionResult Result { get; private set; } = null!;
    public AnnualTax YearData => years[Result.Year];

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        var year = int.TryParse(Year, NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) && years.ContainsKey(y) ? y : NewestYear;
        Year = year.ToString(CultureInfo.InvariantCulture);
        Status = Statuses.Any(s => s.Value == Status) ? Status : "single";
        Basis = Basis == "known" ? "known" : "hours";
        Input = new OvertimeDeductionInput(year, Statuses.Single(s => s.Value == Status).Status,
            KnowsAmount ? Number(Known) : null, Number(Rate), Number(Hours), Number(Weeks), Number(Magi));
        Result = OvertimeDeductionCalculator.Calculate(Input, years, tables.OvertimeMultiplier);
        return Page();
    }

    /// <summary>Another result for the page's own examples.</summary>
    public OvertimeDeductionResult Example(OvertimeDeductionInput input) => OvertimeDeductionCalculator.Calculate(input, years, tables.OvertimeMultiplier);

    /// <summary>What overtime-deduction.js needs: each year's income-tax sections and the federal overtime multiple.</summary>
    public string ClientJson
    {
        get
        {
            var byYear = new JsonObject();
            foreach (var (y, data) in years.OrderBy(kv => kv.Key)) byYear[y.ToString(CultureInfo.InvariantCulture)] = JsonNode.Parse(data.ClientJson);
            return new JsonObject { ["years"] = byYear, ["overtimeMultiplier"] = tables.OvertimeMultiplier }.ToJsonString();
        }
    }

    /// <summary>Every source the page cites, across the filing years, by key.</summary>
    public IReadOnlyDictionary<string, TaxSource> AllSources =>
        years.Values.SelectMany(y => y.Sources).Concat(tables.Sources)
            .GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.First().Value);

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => years.Values.SelectMany(y => y.Sources.Values).Max(s => s.Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free no tax on overtime calculator: see how much of your overtime you can deduct under the 2025 law and the federal tax it saves, for 2025 or 2026.";

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
