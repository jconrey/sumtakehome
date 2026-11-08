using Pay.Core;

namespace Pay.Tests;

public class WeightedOvertimeCalculatorTests
{
    private const string VectorName = "weighted-overtime";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorRow(string? Rate, string? Hours);

    public sealed record VectorInput(List<VectorRow> Rows, string? OtherPay);

    public sealed record VectorExpected(
        double HoursWorked, double OvertimeHours, double? RegularRate, double? OvertimeRate,
        double StraightPay, double OvertimePremium, double WeeklyPay, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = WeightedOvertimeCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.HoursWorked, r.HoursWorked, 1e-9);
        Assert.Equal(e.OvertimeHours, r.OvertimeHours, 1e-9);
        if (e.RegularRate is null) Assert.Null(r.RegularRate);
        else Assert.Equal(e.RegularRate.Value, r.RegularRate!.Value, 1e-6);
        if (e.OvertimeRate is null) Assert.Null(r.OvertimeRate);
        else Assert.Equal(e.OvertimeRate.Value, r.OvertimeRate!.Value, 1e-6);
        Assert.Equal(e.StraightPay, r.StraightPay, tol);
        Assert.Equal(e.OvertimePremium, r.OvertimePremium, tol);
        Assert.Equal(e.WeeklyPay, r.WeeklyPay, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Theory]
    [InlineData(22.37, 47)]
    [InlineData(25, 50)]
    [InlineData(19.99, 42.5)]
    public void One_rate_matches_the_overtime_calculator(double rate, double hours)
    {
        var weighted = WeightedOvertimeCalculator.Calculate(new WeightedOvertimeInput([new PayRateHours(rate, hours)]), Tables);
        var overtime = OvertimeCalculator.Calculate(new OvertimeInput(rate, hours, PayFrequency.Weekly), Tables);

        Assert.Equal(overtime.WeeklyPay, weighted.WeeklyPay);
        Assert.Equal(overtime.OvertimePremium, weighted.OvertimePremium);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static WeightedOvertimeInput ToInput(VectorInput i) => new(
        i.Rows.Select(r => new PayRateHours(PaycheckTaxCalculatorTests.Number(r.Rate), PaycheckTaxCalculatorTests.Number(r.Hours))).ToList(),
        PaycheckTaxCalculatorTests.Number(i.OtherPay));
}
