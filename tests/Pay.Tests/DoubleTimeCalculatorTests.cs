using Pay.Core;

namespace Pay.Tests;

public class DoubleTimeCalculatorTests
{
    private const string VectorName = "double-time";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(string? Rate, string? RegularHours, string? OvertimeHours, string? DoubleTimeHours);

    public sealed record VectorExpected(
        double HoursWorked, double RegularHours, double OvertimeHours, double DoubleTimeHours,
        double OvertimeRate, double DoubleTimeRate, double RegularPay, double OvertimePay, double DoubleTimePay,
        double TotalPay, double? AverageHourly, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = DoubleTimeCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.HoursWorked, r.HoursWorked, 1e-9);
        Assert.Equal(e.RegularHours, r.RegularHours, 1e-9);
        Assert.Equal(e.OvertimeHours, r.OvertimeHours, 1e-9);
        Assert.Equal(e.DoubleTimeHours, r.DoubleTimeHours, 1e-9);
        Assert.Equal(e.OvertimeRate, r.OvertimeRate, 1e-6);
        Assert.Equal(e.DoubleTimeRate, r.DoubleTimeRate, 1e-6);
        Assert.Equal(e.RegularPay, r.RegularPay, tol);
        Assert.Equal(e.OvertimePay, r.OvertimePay, tol);
        Assert.Equal(e.DoubleTimePay, r.DoubleTimePay, tol);
        Assert.Equal(e.TotalPay, r.TotalPay, tol);
        if (e.AverageHourly is null) Assert.Null(r.AverageHourly);
        else Assert.Equal(e.AverageHourly.Value, r.AverageHourly!.Value, 1e-6);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Fact]
    public void Double_time_rate_is_the_california_rule()
    {
        var r = DoubleTimeCalculator.Calculate(new DoubleTimeInput(10, 0, 0, 0), Tables);
        Assert.Equal(10 * Tables.StateOvertime["CA"].DoubleTimeMultiplier!.Value, r.DoubleTimeRate);
        Assert.Equal(10 * Tables.OvertimeMultiplier, r.OvertimeRate);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static DoubleTimeInput ToInput(VectorInput i) => new(
        PaycheckTaxCalculatorTests.Number(i.Rate), PaycheckTaxCalculatorTests.Number(i.RegularHours),
        PaycheckTaxCalculatorTests.Number(i.OvertimeHours), PaycheckTaxCalculatorTests.Number(i.DoubleTimeHours));
}
