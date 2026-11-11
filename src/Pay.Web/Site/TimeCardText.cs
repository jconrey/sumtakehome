using Pay.Core;
using static Pay.Web.Site.NumberText;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What the time card page says about a result. Mirror of wwwroot/js/calc/time-card-text.js; both are checked against
/// data/test-vectors/time-card-text.json. <c>rate</c> is the hourly rate as the engine read it.
/// </summary>
public static class TimeCardText
{
    /// <summary>The days of a workweek as the form labels them, from its first day.</summary>
    public static readonly IReadOnlyList<string> DayNames = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    /// <summary>Minutes as hours:minutes, to the nearest minute: 38:30, 0:45, 1,000:00.</summary>
    public static string Clock(double minutes)
    {
        var whole = (long)PaycheckTaxCalculator.RoundHalfUp(minutes, 0);
        return $"{Format(whole / 60, 0)}:{whole % 60:00}";
    }

    /// <summary>"38:30 (38.5 hours)".</summary>
    public static string Both(double minutes) => $"{Clock(minutes)} ({Hours(minutes / 60)})";

    /// <summary>Minutes from the day's midnight as a 12-hour time, "(next day)" from 24 hours on: 9:00 AM, 6:30 AM (next day).</summary>
    public static string TimeOfDay(double minutes)
    {
        var whole = (long)minutes;
        var m = whole % TimeCardCalculator.DayMinutes;
        var h = m / 60;
        var text = $"{(h % 12 == 0 ? 12 : h % 12)}:{m % 60:00} {(h < 12 ? "AM" : "PM")}";
        return whole >= TimeCardCalculator.DayMinutes ? text + " (next day)" : text;
    }

    /// <summary>A day's label: "Mon", or "Mon (week 2)" on a two-week card.</summary>
    public static string DayLabel(int index, int weeks) =>
        weeks == 2 ? $"{DayNames[index % 7]} (week {index / 7 + 1})" : DayNames[index % 7];

    /// <summary>The total beside a day's inputs: "8:00 (8 hours)", a prompt when only one time is in, or nothing.</summary>
    public static string DayTotal(TimeCardDayResult d) =>
        d.Worked ? Both(d.Minutes) : d.Incomplete ? "Enter both times to count this day." : "";

    public static string AnswerText(TimeCardResult r, double rate)
    {
        if (!r.Days.Any(d => d.Worked)) return "Enter a clock-in and clock-out time for each day you worked to add up your hours.";
        var text = $"{Clock(r.TotalMinutes)} worked, or {Hours(r.HoursWorked)}";
        if (r.OvertimeHours > 0) text += $", including {Hours(r.OvertimeHours)} of overtime";
        return text + (rate > 0
            ? $": {Money(r.TotalPay)} before taxes at {Rate(rate)} an hour."
            : ". Add your hourly rate to see your pay.");
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(TimeCardResult r, double rate, TaxTables t)
    {
        var lines = new List<(string, string)>();
        if (r.Weeks == 2)
        {
            for (var w = 0; w < r.WeekMinutes.Count; w++) lines.Add(($"Week {w + 1}", Both(r.WeekMinutes[w])));
        }
        lines.Add(("Total hours", Both(r.TotalMinutes)));
        lines.Add(("Regular hours", Hours(r.RegularHours)));
        lines.Add(($"Overtime hours (over {Format(t.OvertimeWeeklyHours, 2)} in a workweek)", Hours(r.OvertimeHours)));
        if (rate > 0)
        {
            lines.Add(($"Regular pay ({Hours(r.RegularHours)} × {Rate(rate)})", Money(r.RegularPay)));
            lines.Add(($"Overtime pay ({Hours(r.OvertimeHours)} × {Rate(r.OvertimeRate)})", Money(r.OvertimePay)));
            lines.Add(("Total pay", Money(r.TotalPay)));
        }
        return lines;
    }

    /// <summary>Each day worked: its label, the times used, and its hours as h:mm and as a decimal.</summary>
    public static IReadOnlyList<(string Day, string Times, string Clock, string Decimal)> DayRows(TimeCardResult r) =>
        r.Days.Select((d, i) => (d, i)).Where(x => x.d.Worked)
            .Select(x => (DayLabel(x.i, r.Weeks), $"{TimeOfDay(x.d.InMinutes!.Value)} – {TimeOfDay(x.d.OutMinutes!.Value)}",
                Clock(x.d.Minutes), Format(x.d.Minutes / 60, 2)))
            .ToList();

    public static IReadOnlyList<string> Notes(TimeCardResult r, TaxTables t)
    {
        var notes = new List<string>();
        if (r.RoundMinutes > 0)
        {
            notes.Add($"Clock times rounded to the nearest {Format(r.RoundMinutes, 0)} minutes. Federal rules accept rounding only if, over time, it doesn't shortchange you for time you actually worked.");
        }
        var incomplete = r.Days.Count(d => d.Incomplete);
        if (incomplete > 0)
        {
            notes.Add(incomplete == 1
                ? "A day with only one of its times entered isn't counted."
                : $"{incomplete} days with only one of their times entered aren't counted.");
        }
        if (r.Days.Any(d => d.Overnight))
        {
            notes.Add("A clock-out earlier than the clock-in counts as the next day, for a shift past midnight.");
        }
        var shortBreaks = r.Days.Count(d => d.ShortBreak);
        if (shortBreaks > 0)
        {
            var meal = Format(t.TimeCard.MealBreakMinutes, 0);
            notes.Add((shortBreaks == 1 ? $"One day has an unpaid break under {meal} minutes." : $"{shortBreaks} days have unpaid breaks under {meal} minutes.")
                + $" Federal rules count short rest breaks as hours worked; a meal break is ordinarily {meal} minutes or more, so check that it's really unpaid.");
        }
        if (r.Weeks == 2)
        {
            notes.Add("Overtime is figured for each workweek on its own: federal law doesn't average hours over two weeks.");
        }
        return notes;
    }
}
