using Pay.Core;

namespace Pay.Tests;

public class OvertimeCalculatorTests
{
    private const string VectorName = "overtime";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(string? Rate, string? Hours, string? Frequency, string? Multiplier);

    public sealed record VectorExpected(
        double RegularHours, double OvertimeHours, double Multiplier, double OvertimeRate,
        double RegularPay, double OvertimePay, double OvertimePremium, double WeeklyPay, double PerPaycheck, double YearlyPay,
        double? AverageHourly, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = OvertimeCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.RegularHours, r.RegularHours, 1e-9);
        Assert.Equal(e.OvertimeHours, r.OvertimeHours, 1e-9);
        Assert.Equal(e.Multiplier, r.Multiplier, 1e-9);
        Assert.Equal(e.OvertimeRate, r.OvertimeRate, 1e-6);
        Assert.Equal(e.RegularPay, r.RegularPay, tol);
        Assert.Equal(e.OvertimePay, r.OvertimePay, tol);
        Assert.Equal(e.OvertimePremium, r.OvertimePremium, tol);
        Assert.Equal(e.WeeklyPay, r.WeeklyPay, tol);
        Assert.Equal(e.PerPaycheck, r.PerPaycheck, tol);
        Assert.Equal(e.YearlyPay, r.YearlyPay, tol);
        if (e.AverageHourly is null) Assert.Null(r.AverageHourly);
        else Assert.Equal(e.AverageHourly.Value, r.AverageHourly!.Value, 1e-6);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Theory]
    [InlineData(22.50, 45, PayFrequency.Biweekly)]
    [InlineData(22.37, 47, PayFrequency.Semimonthly)]
    [InlineData(18, 50, PayFrequency.Monthly)]
    public void Per_paycheck_matches_the_paycheck_calculator_gross_pay(double rate, double hours, PayFrequency frequency)
    {
        var overtime = OvertimeCalculator.Calculate(new OvertimeInput(rate, hours, frequency), Tables);
        var paycheck = PaycheckTaxCalculator.Calculate(
            new PaycheckInput(WorkerType.W2, 0, frequency, FilingStatus.Single, Hourly: new HourlyPay(rate, hours)), Tables);

        Assert.Equal(paycheck.GrossPay, overtime.PerPaycheck);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static OvertimeInput ToInput(VectorInput i) => new(
        PaycheckTaxCalculatorTests.Number(i.Rate),
        PaycheckTaxCalculatorTests.Number(i.Hours),
        i.Frequency switch
        {
            "biweekly" => PayFrequency.Biweekly,
            "semimonthly" => PayFrequency.Semimonthly,
            "monthly" => PayFrequency.Monthly,
            _ => PayFrequency.Weekly,
        },
        PaycheckTaxCalculatorTests.Number(i.Multiplier));
}
