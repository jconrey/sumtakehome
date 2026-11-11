using Pay.Core;

namespace Pay.Tests;

public class ContractorTaxCalculatorTests
{
    private const string VectorName = "contractor-tax";
    private static readonly ContractorTaxData Data = ContractorTaxData.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(string? Status, string? Income, string? Expenses);

    public sealed record VectorExpected(
        string Status, double Income, double Expenses, double NetProfit, double NetEarnings, bool OwesSelfEmploymentTax,
        double SeSocialSecurity, double SeMedicare, double SelfEmploymentTax, double SeDeduction, double Agi,
        double StandardDeduction, double TaxableBeforeQbi, double Qbi, bool QbiEstimated, double QbiDeduction,
        double TaxableIncome, double IncomeTax, double MarginalRate, double AdditionalMedicareTax, double TotalTax,
        double Quarterly, double CurrentYearSafeHarbor, bool EstimatedPaymentsRequired, double? SetAsidePercent,
        double LeftAfterTax, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = ContractorTaxCalculator.Calculate(ToInput(vector.Input), Data);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.Status, OvertimeDeductionCalculatorTests.StatusKey(r.Status));
        Assert.Equal(e.OwesSelfEmploymentTax, r.OwesSelfEmploymentTax);
        Assert.Equal(e.QbiEstimated, r.QbiEstimated);
        Assert.Equal(e.EstimatedPaymentsRequired, r.EstimatedPaymentsRequired);
        foreach (var (want, got, name) in new[]
        {
            (e.Income, r.Income, "income"), (e.Expenses, r.Expenses, "expenses"), (e.NetProfit, r.NetProfit, "netProfit"),
            (e.NetEarnings, r.NetEarnings, "netEarnings"), (e.SeSocialSecurity, r.SeSocialSecurity, "seSocialSecurity"),
            (e.SeMedicare, r.SeMedicare, "seMedicare"), (e.SelfEmploymentTax, r.SelfEmploymentTax, "selfEmploymentTax"),
            (e.SeDeduction, r.SeDeduction, "seDeduction"), (e.Agi, r.Agi, "agi"),
            (e.StandardDeduction, r.StandardDeduction, "standardDeduction"), (e.TaxableBeforeQbi, r.TaxableBeforeQbi, "taxableBeforeQbi"),
            (e.Qbi, r.Qbi, "qbi"), (e.QbiDeduction, r.QbiDeduction, "qbiDeduction"), (e.TaxableIncome, r.TaxableIncome, "taxableIncome"),
            (e.IncomeTax, r.IncomeTax, "incomeTax"), (e.AdditionalMedicareTax, r.AdditionalMedicareTax, "additionalMedicareTax"),
            (e.TotalTax, r.TotalTax, "totalTax"), (e.Quarterly, r.Quarterly, "quarterly"),
            (e.CurrentYearSafeHarbor, r.CurrentYearSafeHarbor, "currentYearSafeHarbor"), (e.LeftAfterTax, r.LeftAfterTax, "leftAfterTax"),
        })
        {
            Assert.True(Math.Abs(want - got) <= tol, $"{name}: expected {want}, got {got}");
        }
        Assert.Equal(e.MarginalRate, r.MarginalRate, 1e-9);
        if (e.SetAsidePercent is { } pct) Assert.Equal(pct, r.SetAsidePercent!.Value, 1e-6);
        else Assert.Null(r.SetAsidePercent);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Fact]
    public void Quarterly_payments_add_up_to_the_total_within_a_few_cents()
    {
        foreach (var income in new[] { 1000.0, 33333.33, 60000, 123456.78 })
        {
            var r = ContractorTaxCalculator.Calculate(new ContractorTaxInput(ReturnStatus.Single, income, 0), Data);
            Assert.True(Math.Abs(r.Quarterly * Data.Installments - r.TotalTax) <= 0.02 + 1e-9, $"{income}: {r.Quarterly} x 4 vs {r.TotalTax}");
        }
    }

    [Fact]
    public void More_income_never_lowers_the_tax()
    {
        foreach (var status in Enum.GetValues<ReturnStatus>())
        {
            var previous = 0.0;
            for (var income = 0.0; income <= 600000; income += 2500)
            {
                var total = ContractorTaxCalculator.Calculate(new ContractorTaxInput(status, income, 0), Data).TotalTax;
                Assert.True(total >= previous - 0.005, $"{status} {income}: {total} < {previous}");
                previous = total;
            }
        }
    }

    [Fact]
    public void The_paycheck_engine_uses_the_same_self_employment_tax()
    {
        var t = Data.Tables;
        var paycheck = PaycheckTaxCalculator.Calculate(new PaycheckInput(WorkerType.Contractor1099, 0, PayFrequency.Monthly, FilingStatus.Single, AnnualPay: 60000), t);
        var r = ContractorTaxCalculator.Calculate(new ContractorTaxInput(ReturnStatus.Single, 60000, 0), Data);
        Assert.Equal(r.SelfEmploymentTax, paycheck.Trace.Single(s => s.Id == "se.annual").Amount, 0.005);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static ContractorTaxInput ToInput(VectorInput i) => new(
        i.Status switch
        {
            "married" => ReturnStatus.MarriedJointly,
            "headOfHousehold" => ReturnStatus.HeadOfHousehold,
            "marriedSeparately" => ReturnStatus.MarriedSeparately,
            _ => ReturnStatus.Single,
        },
        PaycheckTaxCalculatorTests.Number(i.Income),
        PaycheckTaxCalculatorTests.Number(i.Expenses));
}
