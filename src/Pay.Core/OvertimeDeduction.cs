using System.Text.Json;

namespace Pay.Core;

/// <summary>Filing statuses on a tax return. The paycheck engine's <see cref="FilingStatus"/> folds married filing
/// separately into single, as Form W-4 does; a return can't, because the overtime deduction requires a joint return.</summary>
public enum ReturnStatus { Single, MarriedJointly, HeadOfHousehold, MarriedSeparately }

/// <summary>One row of a yearly tax rate table: the tax is <see cref="Base"/> + <see cref="Rate"/> × (taxable income − <see cref="Over"/>).</summary>
public sealed record RateRow(double Over, double Base, double Rate);

/// <summary>
/// A year's figures for a tax return (not withholding), from data/tax/&lt;year&gt;/income-tax.json: the tax rate tables,
/// the standard deduction and the qualified overtime deduction's limits. Each section names its source.
/// </summary>
public sealed class AnnualTax
{
    public int Year { get; private init; }
    public IReadOnlyDictionary<ReturnStatus, IReadOnlyList<RateRow>> Rates { get; private init; } = null!;
    public string RatesSource { get; private init; } = "";
    public IReadOnlyDictionary<ReturnStatus, double> StandardDeduction { get; private init; } = null!;
    public string StandardDeductionSource { get; private init; } = "";
    /// <summary>The deduction's cap and phase-out start by status; married filing separately has none.</summary>
    public IReadOnlyDictionary<ReturnStatus, double> OvertimeCap { get; private init; } = null!;
    public IReadOnlyDictionary<ReturnStatus, double> OvertimePhaseOutStart { get; private init; } = null!;
    public double OvertimePhaseOutStep { get; private init; }
    public double OvertimePhaseOutReduction { get; private init; }
    public string OvertimeSource { get; private init; } = "";
    public string OvertimeCite { get; private init; } = "";
    public IReadOnlyDictionary<string, TaxSource> Sources { get; private init; } = null!;
    /// <summary>The year's income-tax sections, as the page inlines them for overtime-deduction.js.</summary>
    public string ClientJson { get; private init; } = "";

    private static readonly Dictionary<string, ReturnStatus> Keys = new()
    {
        ["single"] = ReturnStatus.Single,
        ["married"] = ReturnStatus.MarriedJointly,
        ["headOfHousehold"] = ReturnStatus.HeadOfHousehold,
        ["marriedSeparately"] = ReturnStatus.MarriedSeparately,
    };

    /// <summary>The years whose data has the overtime deduction, oldest first.</summary>
    public static IReadOnlyList<int> Years { get; } = TaxData.Years
        .Where(y => TaxData.Load(y)["overtimeDeduction"] is not null).ToList();

    public static AnnualTax Load(int year)
    {
        var merged = TaxData.Load(year);
        using var doc = JsonDocument.Parse(merged.ToJsonString());
        var root = doc.RootElement;
        var rates = root.GetProperty("incomeTaxRates");
        var standard = root.GetProperty("standardDeduction");
        var ot = root.GetProperty("overtimeDeduction");
        var client = new System.Text.Json.Nodes.JsonObject
        {
            ["incomeTaxRates"] = merged["incomeTaxRates"]!.DeepClone(),
            ["standardDeduction"] = merged["standardDeduction"]!.DeepClone(),
            ["overtimeDeduction"] = merged["overtimeDeduction"]!.DeepClone(),
        };
        return new AnnualTax
        {
            Year = year,
            Rates = Keys.ToDictionary(k => k.Value, k => (IReadOnlyList<RateRow>)rates.GetProperty(k.Key).EnumerateArray()
                .Select(r => new RateRow(r[0].GetDouble(), r[1].GetDouble(), r[2].GetDouble())).ToList()),
            RatesSource = rates.GetProperty("source").GetString()!,
            StandardDeduction = Keys.ToDictionary(k => k.Value, k => standard.GetProperty(k.Key).GetDouble()),
            StandardDeductionSource = standard.GetProperty("source").GetString()!,
            OvertimeCap = PerStatus(ot.GetProperty("cap")),
            OvertimePhaseOutStart = PerStatus(ot.GetProperty("phaseOutStart")),
            OvertimePhaseOutStep = ot.GetProperty("phaseOutStep").GetDouble(),
            OvertimePhaseOutReduction = ot.GetProperty("phaseOutReduction").GetDouble(),
            OvertimeSource = ot.GetProperty("source").GetString()!,
            OvertimeCite = ot.GetProperty("cite").GetString()!,
            Sources = root.GetProperty("sources").EnumerateObject().ToDictionary(p => p.Name, p => new TaxSource(
                p.Value.GetProperty("title").GetString()!, p.Value.GetProperty("url").GetString()!,
                p.Value.GetProperty("publisher").GetString()!, DateOnly.Parse(p.Value.GetProperty("retrieved").GetString()!))),
            ClientJson = client.ToJsonString(),
        };
    }

    private static Dictionary<ReturnStatus, double> PerStatus(JsonElement e) =>
        Keys.Where(k => e.TryGetProperty(k.Key, out _)).ToDictionary(k => k.Value, k => e.GetProperty(k.Key).GetDouble());

    /// <summary>The table row for the taxable income: the last whose <see cref="RateRow.Over"/> it reaches.</summary>
    public RateRow Row(ReturnStatus status, double taxable) => Rates[status].Last(r => taxable >= r.Over);

    /// <summary>Tax on the taxable income from the year's rate table, not rounded.</summary>
    public double Tax(ReturnStatus status, double taxable)
    {
        var r = Row(status, taxable);
        return r.Base + r.Rate * (taxable - r.Over);
    }
}

/// <param name="Year">Tax year; one with no data counts as the newest.</param>
/// <param name="KnownQualified">Qualified overtime compensation for the year, when the worker knows it (a W-2 or pay
/// stub); null to work it out from <paramref name="Rate"/>, <paramref name="OvertimeHoursPerWeek"/> and <paramref name="Weeks"/>.</param>
/// <param name="Magi">Modified adjusted gross income for the year; it also stands in for AGI in the tax estimate.</param>
public sealed record OvertimeDeductionInput(
    int Year, ReturnStatus Status, double? KnownQualified, double Rate, double OvertimeHoursPerWeek, double Weeks, double Magi);

/// <summary>
/// The deduction (Cap, Limited = the smaller of qualified and cap, Reduction for income, Deduction) and an estimate of
/// the federal income tax it saves, with the taxable income and tax before and after. Not eligible: married filing
/// separately. MarginalRate is the rate on the last dollar before the deduction.
/// </summary>
public sealed record OvertimeDeductionResult(
    int Year, ReturnStatus Status, bool Eligible, double Qualified, double Cap, double Limited, double Reduction, double Deduction,
    double StandardDeduction, double TaxableBefore, double TaxableAfter, double TaxBefore, double TaxAfter, double TaxSaved,
    double MarginalRate, IReadOnlyList<TraceStep> Trace);

/// <summary>
/// The qualified overtime compensation deduction (26 U.S.C. 225; Schedule 1-A Part III), and the tax it saves as an
/// estimate: taxable income is MAGI less the standard deduction, through the year's rate table with and without the
/// deduction. Qualified overtime worked out from hours is the FLSA premium only: rate × (the federal overtime multiple
/// − 1) × hours, whatever multiple the employer pays (225(c)(1)).
/// Mirror: src/Pay.Web/wwwroot/js/calc/overtime-deduction.js. Both are checked against data/test-vectors/overtime-deduction.json.
/// </summary>
public static class OvertimeDeductionCalculator
{
    /// <param name="years">The years' figures, by year.</param>
    /// <param name="federalOvertimeMultiple">The FLSA multiple (time and one-half), from the current year's federal data.</param>
    public static OvertimeDeductionResult Calculate(OvertimeDeductionInput input, IReadOnlyDictionary<int, AnnualTax> years, double federalOvertimeMultiple)
    {
        var y = years.TryGetValue(input.Year, out var found) ? found : years[years.Keys.Max()];
        var status = input.Status;
        var qualified = Round(input.KnownQualified is { } k
            ? Units.NonNegative(k)
            : Units.NonNegative(input.Rate) * (federalOvertimeMultiple - 1) * Units.NonNegative(input.OvertimeHoursPerWeek) * Units.NonNegative(input.Weeks));
        var magi = Units.NonNegative(input.Magi);
        var eligible = y.OvertimeCap.ContainsKey(status);
        var trace = new List<TraceStep> { new("otd.qualified", qualified, "irc-225") };
        double cap = 0, limited = 0, reduction = 0, deduction = 0;
        if (eligible)
        {
            cap = y.OvertimeCap[status];
            limited = Math.Min(qualified, cap);
            var start = y.OvertimePhaseOutStart[status];
            var steps = magi > start ? Math.Floor((magi - start) / y.OvertimePhaseOutStep) : 0;
            reduction = steps * y.OvertimePhaseOutReduction;
            deduction = Math.Max(0, limited - reduction);
            trace.AddRange(
            [
                new("otd.cap", cap, y.OvertimeSource),
                new("otd.limited", limited, y.OvertimeSource),
                new("otd.magi", magi, null),
                new("otd.phaseOutStart", start, y.OvertimeSource),
                new("otd.reduction", reduction, y.OvertimeSource),
                new("otd.deduction", deduction, y.OvertimeSource),
            ]);
        }
        else
        {
            trace.AddRange([new("otd.magi", magi, null), new("otd.deduction", 0, y.OvertimeSource)]);
        }

        var standard = y.StandardDeduction[status];
        var before = Math.Max(0, magi - standard);
        var after = Math.Max(0, before - deduction);
        var taxBefore = y.Tax(status, before);
        var taxAfter = y.Tax(status, after);
        var saved = Round(taxBefore - taxAfter);
        trace.AddRange(
        [
            new("otd.standardDeduction", standard, y.StandardDeductionSource),
            new("otd.taxableBefore", before, null),
            new("otd.taxBefore", taxBefore, y.RatesSource),
            new("otd.taxableAfter", after, null),
            new("otd.taxAfter", taxAfter, y.RatesSource),
            new("otd.taxSaved", saved, null),
        ]);
        return new OvertimeDeductionResult(y.Year, status, eligible, qualified, cap, limited, reduction, deduction, standard,
            before, after, taxBefore, taxAfter, saved, y.Row(status, before).Rate, trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
