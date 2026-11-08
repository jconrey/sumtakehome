using Pay.Core;

namespace Pay.Tests;

public class StateOvertimeCalculatorTests
{
    private const string VectorName = "california-overtime";
    private static readonly TaxTables Tables = TaxTables.Load();
    public static StateOvertimeRule California => Tables.StateOvertime["CA"];

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(string? Rate, List<string?> Days);

    public sealed record VectorDay(double Regular, double Overtime, double DoubleTime);

    public sealed record VectorExpected(
        double HoursWorked, bool SeventhDay, List<VectorDay> Days,
        double RegularHours, double OvertimeHours, double DoubleTimeHours, double WeeklyOvertimeHours,
        double OvertimeRate, double DoubleTimeRate, double RegularPay, double OvertimePay, double DoubleTimePay,
        double WeeklyPay, double FederalPay, double StateExtra, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = StateOvertimeCalculator.Calculate(ToInput(vector.Input), California, Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.HoursWorked, r.HoursWorked, 1e-9);
        Assert.Equal(e.SeventhDay, r.SeventhDay);
        Assert.Equal(e.Days.Count, r.Days.Count);
        foreach (var (want, got) in e.Days.Zip(r.Days))
        {
            Assert.Equal(want.Regular, got.Regular, 1e-9);
            Assert.Equal(want.Overtime, got.Overtime, 1e-9);
            Assert.Equal(want.DoubleTime, got.DoubleTime, 1e-9);
        }
        Assert.Equal(e.RegularHours, r.RegularHours, 1e-9);
        Assert.Equal(e.OvertimeHours, r.OvertimeHours, 1e-9);
        Assert.Equal(e.DoubleTimeHours, r.DoubleTimeHours, 1e-9);
        Assert.Equal(e.WeeklyOvertimeHours, r.WeeklyOvertimeHours, 1e-9);
        Assert.Equal(e.OvertimeRate, r.OvertimeRate, 1e-6);
        Assert.Equal(e.DoubleTimeRate, r.DoubleTimeRate, 1e-6);
        Assert.Equal(e.RegularPay, r.RegularPay, tol);
        Assert.Equal(e.OvertimePay, r.OvertimePay, tol);
        Assert.Equal(e.DoubleTimePay, r.DoubleTimePay, tol);
        Assert.Equal(e.WeeklyPay, r.WeeklyPay, tol);
        Assert.Equal(e.FederalPay, r.FederalPay, tol);
        Assert.Equal(e.StateExtra, r.StateExtra, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Theory]
    [InlineData(22.37, 47)]
    [InlineData(25, 40)]
    public void Federal_pay_matches_the_overtime_calculator(double rate, double hours)
    {
        // Spread the hours over the first five days; the federal figure only looks at the week's total.
        var days = Enumerable.Repeat(hours / 5, 5).ToList();
        var state = StateOvertimeCalculator.Calculate(new StateOvertimeInput(rate, days), California, Tables);
        var federal = OvertimeCalculator.Calculate(new OvertimeInput(rate, hours, PayFrequency.Weekly), Tables);

        Assert.Equal(federal.WeeklyPay, state.FederalPay);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static StateOvertimeInput ToInput(VectorInput i) =>
        new(PaycheckTaxCalculatorTests.Number(i.Rate), i.Days.Select(PaycheckTaxCalculatorTests.Number).ToList());
}
