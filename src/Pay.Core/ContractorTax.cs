using System.Globalization;
using System.Text.Json;

namespace Pay.Core;

/// <summary>
/// Self-employment tax on a year's net profit, before any rounding: net earnings (net profit × the share subject to the
/// tax), and its Social Security part (up to the wage base) and Medicare part. Net earnings under the minimum owe none
/// (Schedule SE line 4c), so both parts are zero.
/// </summary>
public sealed record SelfEmploymentFigures(double NetEarnings, bool Owes, double SocialSecurity, double Medicare)
{
    public double Total => SocialSecurity + Medicare;
}

/// <summary>
/// Self-employment tax from the year's figures (fica.json's selfEmployment and socialSecurity sections), shared by the
/// paycheck engine's 1099 mode and the 1099 tax calculator. Mirror: selfEmploymentFigures in wwwroot/js/calc/paycheck.js.
/// </summary>
public static class SelfEmploymentTax
{
    public static SelfEmploymentFigures Figure(double netProfit, TaxTables t)
    {
        var earnings = Math.Max(0, netProfit) * t.SelfEmploymentFactor;
        var owes = earnings >= t.SelfEmploymentMinimum;
        return new SelfEmploymentFigures(earnings, owes,
            owes ? Math.Min(earnings, t.SocialSecurityWageBase) * t.SelfEmploymentSocialSecurityRate : 0,
            owes ? earnings * t.SelfEmploymentMedicareRate : 0);
    }
}

/// <summary>
/// The 1099 tax calculator's figures beyond self-employment tax and the rate tables, from
/// data/tax/&lt;year&gt;/self-employment.json: the QBI deduction (Form 8995), Additional Medicare Tax thresholds and the
/// estimated tax payment rules (Form 1040-ES). Holds the year's <see cref="TaxTables"/> and <see cref="AnnualTax"/> too.
/// </summary>
public sealed class ContractorTaxData
{
    public TaxTables Tables { get; private init; } = null!;
    public AnnualTax Annual { get; private init; } = null!;
    public double QbiRate { get; private init; }
    public double QbiIncomeLimitRate { get; private init; }
    /// <summary>Taxable income before the deduction above which Form 8995-A's limits apply (not modeled).</summary>
    public IReadOnlyDictionary<ReturnStatus, double> QbiThreshold { get; private init; } = null!;
    public double QbiMinimumDeduction { get; private init; }
    public double QbiMinimumIncome { get; private init; }
    public IReadOnlyDictionary<ReturnStatus, double> AdditionalMedicareThreshold { get; private init; } = null!;
    public int Installments { get; private init; }
    public IReadOnlyList<DateOnly> DueDates { get; private init; } = [];
    public double CurrentYearShare { get; private init; }
    public double PriorYearShare { get; private init; }
    public double HigherIncomePriorYearShare { get; private init; }
    public IReadOnlyDictionary<ReturnStatus, double> HigherIncomeAgi { get; private init; } = null!;

    private static readonly Dictionary<string, ReturnStatus> Keys = new()
    {
        ["single"] = ReturnStatus.Single,
        ["married"] = ReturnStatus.MarriedJointly,
        ["headOfHousehold"] = ReturnStatus.HeadOfHousehold,
        ["marriedSeparately"] = ReturnStatus.MarriedSeparately,
    };

    public static ContractorTaxData Load(int year = TaxTables.CurrentYear)
    {
        using var doc = JsonDocument.Parse(TaxData.Load(year).ToJsonString());
        var root = doc.RootElement;
        var qbi = root.GetProperty("qbiDeduction");
        var est = root.GetProperty("estimatedTaxPayments");
        static Dictionary<ReturnStatus, double> PerStatus(JsonElement e) => Keys.ToDictionary(k => k.Value, k => e.GetProperty(k.Key).GetDouble());
        return new ContractorTaxData
        {
            Tables = TaxTables.Load(year),
            Annual = AnnualTax.Load(year),
            QbiRate = qbi.GetProperty("rate").GetDouble(),
            QbiIncomeLimitRate = qbi.GetProperty("incomeLimitRate").GetDouble(),
            QbiThreshold = PerStatus(qbi.GetProperty("threshold")),
            QbiMinimumDeduction = qbi.GetProperty("minimum").GetProperty("deduction").GetDouble(),
            QbiMinimumIncome = qbi.GetProperty("minimum").GetProperty("qualifiedIncome").GetDouble(),
            AdditionalMedicareThreshold = PerStatus(root.GetProperty("additionalMedicareTax").GetProperty("threshold")),
            Installments = est.GetProperty("installments").GetInt32(),
            DueDates = est.GetProperty("dueDates").EnumerateArray().Select(d => DateOnly.ParseExact(d.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToList(),
            CurrentYearShare = est.GetProperty("currentYearShare").GetDouble(),
            PriorYearShare = est.GetProperty("priorYearShare").GetDouble(),
            HigherIncomePriorYearShare = est.GetProperty("higherIncomePriorYearShare").GetDouble(),
            HigherIncomeAgi = PerStatus(est.GetProperty("higherIncomeAgi")),
        };
    }
}

/// <param name="Income">1099 income for the year (what clients pay).</param>
/// <param name="Expenses">Business expenses for the year.</param>
public sealed record ContractorTaxInput(ReturnStatus Status, double Income, double Expenses);

/// <summary>
/// The year's federal tax on 1099 income, by the Form 1040-ES Estimated Tax Worksheet: self-employment tax and its
/// deduction, the standard and QBI deductions, income tax, Additional Medicare Tax, the total, the quarterly payment
/// (a quarter of the total) and 90% of the total. QbiEstimated is false above the Form 8995 threshold, where the QBI
/// deduction is left at zero. SetAsidePercent is the total over the 1099 income (null with none). MarginalRate is the
/// rate on the last dollar of taxable income.
/// </summary>
public sealed record ContractorTaxResult(
    ReturnStatus Status, double Income, double Expenses, double NetProfit, double NetEarnings, bool OwesSelfEmploymentTax,
    double SeSocialSecurity, double SeMedicare, double SelfEmploymentTax, double SeDeduction, double Agi,
    double StandardDeduction, double TaxableBeforeQbi, double Qbi, bool QbiEstimated, double QbiDeduction,
    double TaxableIncome, double IncomeTax, double MarginalRate, double AdditionalMedicareTax, double TotalTax,
    double Quarterly, double CurrentYearSafeHarbor, bool EstimatedPaymentsRequired, double? SetAsidePercent,
    double LeftAfterTax, IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Federal tax for the year on one person's 1099 income and nothing else (no wages, the standard deduction, no
/// credits), following the 2026 Form 1040-ES worksheets: net profit = income − expenses (not below zero); self-employment
/// tax from <see cref="SelfEmploymentTax"/>, to the cent, and half of it deducted; the QBI deduction by Form 8995 (the
/// smaller of 20% of QBI and 20% of taxable income before it, at least the 199A(i) minimum) when under the threshold;
/// income tax from the year's rate schedules; 0.9% Additional Medicare Tax on net earnings over the threshold. Each tax
/// is rounded to the cent; the total is their sum.
/// Mirror: src/Pay.Web/wwwroot/js/calc/contractor-tax.js. Both are checked against data/test-vectors/contractor-tax.json.
/// </summary>
public static class ContractorTaxCalculator
{
    public static ContractorTaxResult Calculate(ContractorTaxInput input, ContractorTaxData d)
    {
        var t = d.Tables;
        var y = d.Annual;
        var status = input.Status;
        var income = Units.NonNegative(input.Income);
        var expenses = Units.NonNegative(input.Expenses);
        var net = Math.Max(0, income - expenses);
        var se = SelfEmploymentTax.Figure(net, t);
        var seTax = Round(se.Total);
        var seDeduction = Round(seTax * t.SelfEmploymentDeductibleShare);
        var agi = net - seDeduction;
        var standard = y.StandardDeduction[status];
        var before = Math.Max(0, agi - standard);
        var qbi = Math.Max(0, net - seDeduction);
        var qbiEstimated = before <= d.QbiThreshold[status];
        var qbiDeduction = qbiEstimated
            ? Round(Math.Max(Math.Min(qbi * d.QbiRate, before * d.QbiIncomeLimitRate), qbi >= d.QbiMinimumIncome ? d.QbiMinimumDeduction : 0))
            : 0;
        var taxable = Math.Max(0, before - qbiDeduction);
        var incomeTax = Round(y.Tax(status, taxable));
        var seIncome = se.Owes ? se.NetEarnings : 0;
        var additional = Round(t.AdditionalMedicareRate * Math.Max(0, seIncome - d.AdditionalMedicareThreshold[status]));
        var total = Round(incomeTax + seTax + additional);
        var quarterly = Round(total / d.Installments);
        var trace = new List<TraceStep>
        {
            new("c1099.income", income, null),
            new("c1099.expenses", expenses, null),
            new("c1099.netProfit", net, null),
            new("c1099.netEarnings", se.NetEarnings, "tc554"),
            new("c1099.seSocialSecurity", se.SocialSecurity, "tc554"),
            new("c1099.seMedicare", se.Medicare, "tc554"),
            new("c1099.seTax", seTax, "sch-se-2026"),
            new("c1099.seDeduction", seDeduction, "tc554"),
            new("c1099.agi", agi, null),
            new("c1099.standardDeduction", standard, y.StandardDeductionSource),
            new("c1099.taxableBeforeQbi", before, null),
            new("c1099.qbi", qbi, "i8995"),
            new("c1099.qbiDeduction", qbiDeduction, "f8995"),
            new("c1099.taxableIncome", taxable, null),
            new("c1099.incomeTax", incomeTax, y.RatesSource),
            new("c1099.additionalMedicare", additional, "p505-2026"),
            new("c1099.totalTax", total, null),
            new("c1099.quarterly", quarterly, "f1040es-2026"),
        };
        return new ContractorTaxResult(status, income, expenses, net, se.NetEarnings, se.Owes, se.SocialSecurity, se.Medicare,
            seTax, seDeduction, agi, standard, before, qbi, qbiEstimated, qbiDeduction, taxable, incomeTax,
            y.Row(status, taxable).Rate, additional, total, quarterly, Round(total * d.CurrentYearShare),
            total >= t.EstimatedTaxThreshold, income > 0 ? total / income * 100 : null, net - total, trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
