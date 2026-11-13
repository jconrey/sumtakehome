using System.Globalization;
using Pay.Core;

namespace Pay.Tests;

public class TimeOffPlannerTests
{
    private const string VectorName = "pto-planner";
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(
        string Start, List<string> Holidays, List<string> Custom, string? Weekend, string? PerPaycheck, string? Frequency,
        string? NextPayday, string? Balance, string? Cap, string? HoursPerDay, string? Carryover, string? Reserve);

    public sealed record VectorHoliday(string Date, string Name);

    public sealed record VectorBreak(string Start, string End, int Days, int PtoDays, double? PtoHours, List<string> Holidays, double? BalanceAfter);

    public sealed record VectorExpected(
        string Start, string End, List<VectorHoliday> Holidays, int Paydays, int Candidates, List<VectorBreak> Breaks,
        List<VectorBreak> Ideas, int DaysOff, int PtoDays, double PtoHours, double Accrued, double LostToCap,
        double Forfeited, double EndBalance, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    /// <summary>The same reading of typed entries as Pages/Pto.cshtml.cs.</summary>
    public static PlannerInput ToInput(VectorInput v) => new(
        TimeOffPlanner.ParseDate(v.Start)!.Value,
        v.Holidays,
        v.Custom.Select(TimeOffPlanner.ParseDate).OfType<DateOnly>().ToList(),
        v.Weekend != "none",
        Number(v.PerPaycheck),
        v.Frequency switch
        {
            "biweekly" => PayFrequency.Biweekly,
            "semimonthly" => PayFrequency.Semimonthly,
            "monthly" => PayFrequency.Monthly,
            _ => PayFrequency.Weekly,
        },
        TimeOffPlanner.ParseDate(v.NextPayday),
        Number(v.Balance),
        Number(v.Cap),
        Number(v.HoursPerDay),
        double.TryParse(v.Carryover, NumberStyles.Float, CultureInfo.InvariantCulture, out var c) && double.IsFinite(c) ? c : null,
        Number(v.Reserve));

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = TimeOffPlanner.Calculate(ToInput(vector.Input), Tables.Holidays);
        var e = vector.Expected;
        var tol = file.Tolerance;

        Assert.Equal(e.Start, Iso(r.Start));
        Assert.Equal(e.End, Iso(r.End));
        Assert.Equal(e.Holidays.Select(h => (h.Date, h.Name)), r.Holidays.Select(h => (Iso(h.Date), h.Name)));
        Assert.Equal(e.Paydays, r.Paydays);
        Assert.Equal(e.Candidates, r.Candidates);
        AssertBreaks(e.Breaks, r.Breaks, tol);
        AssertBreaks(e.Ideas, r.Ideas, tol);
        Assert.Equal(e.DaysOff, r.DaysOff);
        Assert.Equal(e.PtoDays, r.PtoDays);
        Assert.Equal(e.PtoHours, r.PtoHours, tol);
        Assert.Equal(e.Accrued, r.Accrued, tol);
        Assert.Equal(e.LostToCap, r.LostToCap, tol);
        Assert.Equal(e.Forfeited, r.Forfeited, tol);
        Assert.Equal(e.EndBalance, r.EndBalance, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
        Assert.Equal(TimeOffPlanner.HorizonDays, r.Days.Count);
        Assert.Equal(r.PtoDays, r.Days.Count(d => d.Kind == "pto"));
        Assert.Equal(r.Paydays, r.Days.Count(d => d.Payday));
    }

    private static void AssertBreaks(List<VectorBreak> want, IReadOnlyList<TimeOffBreak> got, double tol)
    {
        Assert.Equal(want.Select(b => (b.Start, b.End, b.Days, b.PtoDays)), got.Select(b => (Iso(b.Start), Iso(b.End), b.Days, b.PtoDays)));
        foreach (var (w, g) in want.Zip(got))
        {
            Assert.Equal(w.Holidays, g.Holidays);
            if (w.PtoHours is { } hours) Assert.Equal(hours, g.PtoHours, tol);
            if (w.BalanceAfter is { } after) Assert.Equal(after, g.BalanceAfter!.Value, tol);
            else Assert.Null(g.BalanceAfter);
        }
    }

    /// <summary>Golden case: the federal rules give OPM's published observed dates (Federal Holidays, 2026 and 2027).</summary>
    [Theory]
    [InlineData(2026, "2026-01-01 2026-01-19 2026-02-16 2026-05-25 2026-06-19 2026-07-03 2026-09-07 2026-10-12 2026-11-11 2026-11-26 2026-12-25")]
    [InlineData(2027, "2027-01-01 2027-01-18 2027-02-15 2027-05-31 2027-06-18 2027-07-05 2027-09-06 2027-10-11 2027-11-11 2027-11-25 2027-12-24")]
    public void Federal_rules_match_OPM(int year, string dates)
    {
        var h = Tables.Holidays;
        var got = h.Federal.Select(r => Iso(HolidayCalendar.Observed(HolidayCalendar.Date(h, r, year)))).Order();
        Assert.Equal(dates.Split(' '), got);
    }

    [Fact]
    public void Presets_name_known_holidays()
    {
        var keys = Tables.Holidays.All.Select(r => r.Key).ToHashSet();
        Assert.All(Tables.Holidays.Presets.SelectMany(p => p.Holidays), k => Assert.Contains(k, keys));
        Assert.Equal(11, Tables.Holidays.Presets.Single(p => p.Key == "federal").Holidays.Count);
    }

    [Theory]
    [InlineData(2026, "2026-04-05")]
    [InlineData(2027, "2027-03-28")]
    [InlineData(2028, "2028-04-16")]
    public void Easter(int year, string date) => Assert.Equal(date, Iso(HolidayCalendar.Easter(year)));
}
