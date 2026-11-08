using Pay.Core;
using static Pay.Web.Site.NumberText;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What the weighted overtime page says about a result. Mirror of wwwroot/js/calc/weighted-overtime-text.js; both are
/// checked against data/test-vectors/weighted-overtime-text.json.
/// </summary>
public static class WeightedOvertimeText
{
    /// <summary>The overtime premium per hour: the regular rate × (the multiple − 1).</summary>
    public static double HalfRate(WeightedOvertimeResult r, TaxTables t) => (r.RegularRate ?? 0) * (t.OvertimeMultiplier - 1);

    public static string AnswerText(WeightedOvertimeResult r, TaxTables t)
    {
        if (r.RegularRate is not { } rate) return "Enter the hours you worked at each rate to see your regular rate and overtime.";
        return r.OvertimeHours > 0
            ? $"{Hours(r.HoursWorked)} at a weighted average of {Rate(rate)} an hour: {Hours(r.OvertimeHours)} of overtime add {Money(r.OvertimePremium)} on top of straight-time pay."
            : $"{Hours(r.HoursWorked)} at a weighted average of {Rate(rate)} an hour, with no overtime: it starts after {Hours(t.OvertimeWeeklyHours)} in a workweek.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(WeightedOvertimeResult r, TaxTables t)
    {
        var lines = new List<(string, string)> { ($"Straight-time pay ({Hours(r.HoursWorked)})", Money(r.StraightPay)) };
        if (r.RegularRate is { } rate)
        {
            lines.Add(("Regular rate (weighted average)", Rate(rate)));
            lines.Add(($"Overtime premium ({Hours(r.OvertimeHours)} × {Rate(HalfRate(r, t))})", Money(r.OvertimePremium)));
        }
        lines.Add(("Pay for the week", Money(r.WeeklyPay)));
        return lines;
    }

    public static IReadOnlyList<string> Notes(WeightedOvertimeResult r, TaxTables t)
    {
        if (r.OvertimeHours <= 0 || r.OvertimeRate is not { } overtimeRate) return [];
        return
        [
            $"That's {Rate(overtimeRate)} for each overtime hour ({MultipleText(t.OvertimeMultiplier)} of the regular rate): straight time, already in your pay, plus a {Rate(HalfRate(r, t))} premium.",
        ];
    }
}
