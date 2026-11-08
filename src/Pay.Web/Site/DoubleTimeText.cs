using Pay.Core;
using static Pay.Web.Site.NumberText;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What the double time page says about a result. Mirror of wwwroot/js/calc/double-time-text.js; both are checked
/// against data/test-vectors/double-time-text.json. <c>rate</c> is the hourly rate as the engine read it.
/// </summary>
public static class DoubleTimeText
{
    public static string AnswerText(DoubleTimeResult r, double rate)
    {
        if (rate <= 0) return "Enter your hourly rate to see your double time rate and pay.";
        var rates = $"double time on {Rate(rate)} an hour is {Rate(r.DoubleTimeRate)} an hour, and time and a half is {Rate(r.OvertimeRate)}";
        return r.HoursWorked > 0
            ? $"{Hours(r.HoursWorked)} pay {Money(r.TotalPay)}: {rates}."
            : $"{char.ToUpperInvariant(rates[0])}{rates[1..]}.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(DoubleTimeResult r, double rate) =>
    [
        ($"Regular pay ({Hours(r.RegularHours)} × {Rate(rate)})", Money(r.RegularPay)),
        ($"Time and a half ({Hours(r.OvertimeHours)} × {Rate(r.OvertimeRate)})", Money(r.OvertimePay)),
        ($"Double time ({Hours(r.DoubleTimeHours)} × {Rate(r.DoubleTimeRate)})", Money(r.DoubleTimePay)),
        ("Total pay", Money(r.TotalPay)),
    ];

    public static IReadOnlyList<string> Notes(DoubleTimeResult r, TaxTables t)
    {
        var notes = new List<string>();
        if (r.AverageHourly is { } average && r.OvertimeHours + r.DoubleTimeHours > 0)
        {
            notes.Add($"That averages {Rate(average)} an hour across all {Hours(r.HoursWorked)}.");
        }
        if (r.RegularHours > t.OvertimeWeeklyHours)
        {
            notes.Add($"If these are one workweek's hours, federal law makes the {Hours(r.RegularHours - t.OvertimeWeeklyHours)} over {Format(t.OvertimeWeeklyHours, 2)} overtime at time and a half, unless you're exempt.");
        }
        return notes;
    }
}
