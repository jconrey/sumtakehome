using Pay.Core;

namespace Pay.Tests;

public class PtoCalculatorTests
{
    private const string VectorName = "pto";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(
        string? Method, string? Amount, string? Unit, string? HoursPerDay, string? Earn, string? Per, string? HoursPerWeek,
        string? Frequency, string? Balance, string? Cap, string? Paychecks, string? Rate);

    public sealed record VectorExpected(
        double? HoursWorkedPerYear, double YearlyHours, double PerPaycheck, int PaychecksPerYear, double Paychecks,
        double StartBalance, double Cap, double Accrued, double Balance, bool Capped, int? PaychecksToCap,
        double? YearlyDays, double? BalanceDays, double Value, double YearlyValue,
        List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = PtoCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        AssertClose(e.HoursWorkedPerYear, r.HoursWorkedPerYear);
        Assert.Equal(e.YearlyHours, r.YearlyHours, 1e-6);
        Assert.Equal(e.PerPaycheck, r.PerPaycheck, 1e-6);
        Assert.Equal(e.PaychecksPerYear, r.PaychecksPerYear);
        Assert.Equal(e.Paychecks, r.Paychecks);
        Assert.Equal(e.StartBalance, r.StartBalance, 1e-9);
        Assert.Equal(e.Cap, r.Cap, 1e-9);
        Assert.Equal(e.Accrued, r.Accrued, 1e-6);
        Assert.Equal(e.Balance, r.Balance, 1e-6);
        Assert.Equal(e.Capped, r.Capped);
        Assert.Equal(e.PaychecksToCap, r.PaychecksToCap);
        AssertClose(e.YearlyDays, r.YearlyDays);
        AssertClose(e.BalanceDays, r.BalanceDays);
        Assert.Equal(e.Value, r.Value, tol);
        Assert.Equal(e.YearlyValue, r.YearlyValue, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Theory]
    [InlineData(PayFrequency.Weekly)]
    [InlineData(PayFrequency.Biweekly)]
    [InlineData(PayFrequency.Semimonthly)]
    [InlineData(PayFrequency.Monthly)]
    public void A_year_of_paychecks_adds_the_yearly_allowance(PayFrequency frequency)
    {
        var periods = Tables.PayPeriods[frequency];
        var r = PtoCalculator.Calculate(new PtoInput(PtoMethod.PerYear, 15, true, 8, 0, 0, 0, frequency, 0, 0, periods, 0), Tables);
        Assert.Equal(r.YearlyHours, r.Balance, 1e-9);
    }

    [Fact]
    public void The_balance_never_passes_the_cap_by_accruing()
    {
        for (var n = 0; n <= 60; n++)
        {
            var r = PtoCalculator.Calculate(new PtoInput(PtoMethod.PerHourWorked, 0, false, 8, 1, 30, 40, PayFrequency.Biweekly, 10, 80, n, 0), Tables);
            Assert.True(r.Balance <= 80 + 1e-9);
            Assert.Equal(n >= r.PaychecksToCap!.Value ? 80 : r.Balance, r.Balance, 1e-9);
        }
    }

    private static void AssertClose(double? expected, double? actual)
    {
        if (expected is null) Assert.Null(actual);
        else Assert.Equal(expected.Value, actual!.Value, 1e-6);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static PtoInput ToInput(VectorInput i) => new(
        i.Method == "hours" ? PtoMethod.PerHourWorked : PtoMethod.PerYear,
        Number(i.Amount), i.Unit == "days", Number(i.HoursPerDay), Number(i.Earn), Number(i.Per), Number(i.HoursPerWeek),
        Frequency(i.Frequency), Number(i.Balance), Number(i.Cap), Number(i.Paychecks), Number(i.Rate));

    public static PayFrequency Frequency(string? f) => f switch
    {
        "biweekly" => PayFrequency.Biweekly,
        "semimonthly" => PayFrequency.Semimonthly,
        "monthly" => PayFrequency.Monthly,
        _ => PayFrequency.Weekly,
    };

    private static double Number(string? s) => PaycheckTaxCalculatorTests.Number(s);
}
