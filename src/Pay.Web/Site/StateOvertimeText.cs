using Pay.Core;
using static Pay.Web.Site.NumberText;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What a state daily overtime page says about a result. Mirror of wwwroot/js/calc/state-overtime-text.js; both are
/// checked against data/test-vectors/california-overtime-text.json.
/// </summary>
public static class StateOvertimeText
{
    public static string AnswerText(StateOvertimeResult r)
    {
        if (r.HoursWorked <= 0) return "Enter the hours you worked each day to see your overtime.";
        if (r.OvertimeHours <= 0 && r.DoubleTimeHours <= 0)
        {
            return $"{Hours(r.HoursWorked)}, all at your regular rate: no day went over the daily limit and the week didn't go over the weekly limit.";
        }
        var overtime = $"{Hours(r.OvertimeHours)} at time and a half ({Rate(r.OvertimeRate)} an hour)";
        return r.DoubleTimeHours > 0
            ? $"{Hours(r.HoursWorked)}: {Hours(r.RegularHours)} regular, {overtime} and {Hours(r.DoubleTimeHours)} at double time ({Rate(r.DoubleTimeRate)} an hour)."
            : $"{Hours(r.HoursWorked)}: {Hours(r.RegularHours)} regular and {overtime}.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(StateOvertimeResult r, double rate) =>
    [
        ($"Regular pay ({Hours(r.RegularHours)} × {Rate(rate)})", Money(r.RegularPay)),
        ($"Overtime pay ({Hours(r.OvertimeHours)} × {Rate(r.OvertimeRate)})", Money(r.OvertimePay)),
        ($"Double time pay ({Hours(r.DoubleTimeHours)} × {Rate(r.DoubleTimeRate)})", Money(r.DoubleTimePay)),
        ("Pay for the week", Money(r.WeeklyPay)),
    ];

    public static IReadOnlyList<string> Notes(StateOvertimeResult r, StateOvertimeRule rule, TaxTables t)
    {
        var notes = new List<string>();
        if (r.SeventhDay)
        {
            notes.Add($"You worked all {rule.WorkweekDays} days of the workweek, so day {rule.WorkweekDays} is your seventh consecutive day: its first {Hours(rule.SeventhDayDoubleTimeAfter)} are time and a half and any more are double time.");
        }
        if (r.WeeklyOvertimeHours > 0)
        {
            notes.Add($"{Hours(r.WeeklyOvertimeHours)} of overtime come from going over {Format(rule.WeeklyRegularHours, 2)} regular hours in the week; hours already paid as daily overtime don't count toward the {Format(rule.WeeklyRegularHours, 2)}.");
        }
        if (r.StateExtra > 0)
        {
            notes.Add($"Federal law alone, which counts only hours over {Format(t.OvertimeWeeklyHours, 2)} in the week, would pay {Money(r.FederalPay)}: {rule.Name}'s daily rules add {Money(r.StateExtra)}.");
        }
        return notes;
    }
}
