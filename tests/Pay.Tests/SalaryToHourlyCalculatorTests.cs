using Pay.Core;

namespace Pay.Tests;

public class SalaryToHourlyCalculatorTests
{
    private const string VectorName = "salary-to-hourly";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(string? Amount, string? Per, string? HoursPerWeek, string? UnpaidWeeks);

    public sealed record VectorExpected(
        double Amount, string Per, double HoursPerWeek, double UnpaidWeeks, double WeeksWorked, double HoursPerYear,
        double? HourlyRate, double WeeklyPay, double BiweeklyPay, double SemimonthlyPay, double MonthlyPay,
        double YearlyPay, double WorkedWeekPay, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = SalaryToHourlyCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.Amount, r.Amount, 1e-9);
        Assert.Equal(e.Per, SalaryToHourlyCalculator.Key(r.Per));
        Assert.Equal(e.HoursPerWeek, r.HoursPerWeek, 1e-9);
        Assert.Equal(e.UnpaidWeeks, r.UnpaidWeeks, 1e-9);
        Assert.Equal(e.WeeksWorked, r.WeeksWorked, 1e-9);
        Assert.Equal(e.HoursPerYear, r.HoursPerYear, 1e-9);
        if (e.HourlyRate is null) Assert.Null(r.HourlyRate);
        else Assert.Equal(e.HourlyRate.Value, r.HourlyRate!.Value, tol);
        Assert.Equal(e.WeeklyPay, r.WeeklyPay, tol);
        Assert.Equal(e.BiweeklyPay, r.BiweeklyPay, tol);
        Assert.Equal(e.SemimonthlyPay, r.SemimonthlyPay, tol);
        Assert.Equal(e.MonthlyPay, r.MonthlyPay, tol);
        Assert.Equal(e.YearlyPay, r.YearlyPay, tol);
        Assert.Equal(e.WorkedWeekPay, r.WorkedWeekPay, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Fact]
    public void Weeks_and_paychecks_come_from_the_pay_periods()
    {
        var r = SalaryToHourlyCalculator.Calculate(new SalaryToHourlyInput(1, PayPer.Hour, 1), Tables);
        Assert.Equal(Tables.PayPeriods[PayFrequency.Weekly], r.HoursPerYear);
        Assert.Equal(Tables.PayPeriods[PayFrequency.Monthly], SalaryToHourlyCalculator.PeriodsPerYear(PayPer.Month, Tables));
        Assert.Equal(Tables.PayPeriods[PayFrequency.Semimonthly], SalaryToHourlyCalculator.PeriodsPerYear(PayPer.Semimonthly, Tables));
    }

    [Fact]
    public void Hourly_to_salary_and_back_round_trips()
    {
        foreach (var rate in new[] { 15.0, 22.5, 31.25 })
        {
            var yearly = SalaryToHourlyCalculator.Calculate(new SalaryToHourlyInput(rate, PayPer.Hour, 40), Tables).YearlyPay;
            var back = SalaryToHourlyCalculator.Calculate(new SalaryToHourlyInput(yearly, PayPer.Year, 40), Tables);
            Assert.Equal(rate, back.HourlyRate!.Value, 1e-9);
        }
    }

    [Fact]
    public void Query_names_round_trip()
    {
        foreach (var per in Enum.GetValues<PayPer>())
        {
            Assert.Equal(per, SalaryToHourlyCalculator.Parse(SalaryToHourlyCalculator.Key(per)));
        }
        Assert.Equal(PayPer.Year, SalaryToHourlyCalculator.Parse("decade"));
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static SalaryToHourlyInput ToInput(VectorInput i) => new(
        PaycheckTaxCalculatorTests.Number(i.Amount), SalaryToHourlyCalculator.Parse(i.Per),
        PaycheckTaxCalculatorTests.Number(i.HoursPerWeek), PaycheckTaxCalculatorTests.Number(i.UnpaidWeeks));
}
