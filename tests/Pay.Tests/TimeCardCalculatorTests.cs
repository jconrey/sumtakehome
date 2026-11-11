using System.Globalization;
using Pay.Core;

namespace Pay.Tests;

public class TimeCardCalculatorTests
{
    private const string VectorName = "time-card";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>One day as typed.</summary>
    public sealed record VectorDay(string? In, string? Out, string? Break);

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(string? Rate, string? Round, string? Weeks, List<VectorDay> Days);

    public sealed record VectorDayExpected(
        bool Worked, bool Incomplete, bool Overnight, double? InMinutes, double? OutMinutes, double Minutes, bool ShortBreak);

    public sealed record VectorExpected(
        int Weeks, int RoundMinutes, List<VectorDayExpected> Days, List<double> WeekMinutes, double TotalMinutes,
        double HoursWorked, double RegularHours, double OvertimeHours, double OvertimeRate,
        double RegularPay, double OvertimePay, double TotalPay, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = TimeCardCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.Weeks, r.Weeks);
        Assert.Equal(e.RoundMinutes, r.RoundMinutes);
        Assert.Equal(e.Days.Count, r.Days.Count);
        foreach (var (want, got) in e.Days.Zip(r.Days))
        {
            Assert.Equal(want.Worked, got.Worked);
            Assert.Equal(want.Incomplete, got.Incomplete);
            Assert.Equal(want.Overnight, got.Overnight);
            Assert.Equal(want.InMinutes, got.InMinutes);
            Assert.Equal(want.OutMinutes, got.OutMinutes);
            Assert.Equal(want.Minutes, got.Minutes, 1e-9);
            Assert.Equal(want.ShortBreak, got.ShortBreak);
        }
        Assert.Equal(e.WeekMinutes, r.WeekMinutes);
        Assert.Equal(e.TotalMinutes, r.TotalMinutes, 1e-9);
        Assert.Equal(e.HoursWorked, r.HoursWorked, 1e-6);
        Assert.Equal(e.RegularHours, r.RegularHours, 1e-6);
        Assert.Equal(e.OvertimeHours, r.OvertimeHours, 1e-6);
        Assert.Equal(e.OvertimeRate, r.OvertimeRate, 1e-6);
        Assert.Equal(e.RegularPay, r.RegularPay, tol);
        Assert.Equal(e.OvertimePay, r.OvertimePay, tol);
        Assert.Equal(e.TotalPay, r.TotalPay, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Fact]
    public void Rounding_increments_are_the_regulations()
    {
        Assert.Equal([5, 6, 15], Tables.TimeCard.RoundingMinutes);
        Assert.Equal(7, Tables.TimeCard.WorkweekDays);
        Assert.Contains("nearest 5 minutes, or to the nearest one-tenth or quarter of an hour", Tables.TimeCard.RoundingCite);
    }

    [Fact]
    public void Each_workweek_stands_alone()
    {
        // 29 CFR 778.104: 30 hours one week and 50 the next owe overtime for the second week's hours over 40.
        TimeCardDay Day(string i, string o) => new(i, o, 0);
        var off = new TimeCardDay(null, null, 0);
        var days = new List<TimeCardDay> { off };
        days.AddRange(Enumerable.Repeat(Day("08:00", "14:00"), 5));
        days.AddRange([off, off]);
        days.AddRange(Enumerable.Repeat(Day("07:00", "17:00"), 5));
        days.Add(off);
        var r = TimeCardCalculator.Calculate(new TimeCardInput(10, 0, 2, days), Tables);
        Assert.Equal(10, r.OvertimeHours, 1e-9);
    }

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static TimeCardInput ToInput(VectorInput i) => new(
        PaycheckTaxCalculatorTests.Number(i.Rate),
        int.TryParse(i.Round, NumberStyles.None, CultureInfo.InvariantCulture, out var round) ? round : 0,
        i.Weeks?.Trim() == "2" ? 2 : 1,
        i.Days.Select(d => new TimeCardDay(d.In, d.Out, PaycheckTaxCalculatorTests.Number(d.Break))).ToList());
}
