using Pay.Core;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What the PTO page's time-off planner says about a plan. Mirror of wwwroot/js/calc/pto-planner-text.js; both are
/// checked against data/test-vectors/pto-planner-text.json. <c>hoursPerDay</c> is the workday as the engine read it.
/// </summary>
public static class PlannerText
{
    private static readonly string[] Months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    private static readonly string[] Weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    /// <summary>"Sat, Nov 21".</summary>
    public static string ShortDate(DateOnly d) => $"{Weekdays[(int)d.DayOfWeek]}, {Months[d.Month - 1][..3]} {d.Day}";

    /// <summary>"November 11, 2027".</summary>
    public static string LongDate(DateOnly d) => $"{Months[d.Month - 1]} {d.Day}, {d.Year}";

    /// <summary>"Sat, Nov 21 – Sun, Nov 29, 2026", with the year on both ends when they differ.</summary>
    public static string Range(DateOnly start, DateOnly end) =>
        start == end ? $"{ShortDate(start)}, {start.Year}"
        : start.Year == end.Year ? $"{ShortDate(start)} – {ShortDate(end)}, {end.Year}"
        : $"{ShortDate(start)}, {start.Year} – {ShortDate(end)}, {end.Year}";

    /// <summary>"Month 2026" for the calendar.</summary>
    public static string MonthTitle(int year, int month) => $"{Months[month - 1]} {year}";

    /// <summary>A calendar day's classes: "cal-pto", "cal-holiday cal-payday".</summary>
    public static string CellClass(string kind, bool payday) => "cal-" + kind + (payday ? " cal-payday" : "");

    /// <summary>What a screen reader hears after the day's number: " PTO day", " holiday, payday".</summary>
    public static string CellLabel(string kind, bool payday)
    {
        var label = kind switch { "pto" => " PTO day", "holiday" => " holiday", _ => "" };
        return payday ? (label == "" ? " payday" : label + ", payday") : label;
    }

    public static string PtoDays(int n) => n == 1 ? "1 PTO day" : $"{n} PTO days";

    public static string DaysOff(int n) => n == 1 ? "1 day off" : $"{n} days off";

    public static string Breaks(int n) => n == 1 ? "1 break" : $"{n} breaks";

    public static string Answer(PlannerResult r, double hoursPerDay)
    {
        if (hoursPerDay <= 0) return "Enter the hours in your workday above to plan days off around your holidays.";
        if (r.Holidays.Count == 0) return "Pick your holidays to see the best days to take off.";
        if (r.Breaks.Count == 0)
            return "Your PTO doesn't cover a day off next to a holiday in the next 12 months. Check your balance, PTO per paycheck and reserve.";
        return $"Use {PtoDays(r.PtoDays)} ({Hours(r.PtoHours)}) for {DaysOff(r.DaysOff)} in {Breaks(r.Breaks.Count)} by {LongDate(r.End)}.";
    }

    /// <summary>The dates planned and what the plan assumes.</summary>
    public static string AsOf(PlannerResult r) =>
        $"Planned from {LongDate(r.Start)} to {LongDate(r.End)}. An estimate, not a promise: your employer approves time off and may add, round or limit PTO differently. Mondays to Fridays count as workdays.";

    /// <summary>The plan's table: when, days off, PTO used, the holidays it's built on, and the balance after.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> BreakRows(PlannerResult r) =>
        r.Breaks.Select(b => (IReadOnlyList<string>)
            [Range(b.Start, b.End), DaysOff(b.Days), $"{PtoDays(b.PtoDays)} ({Hours(b.PtoHours)})", string.Join(", ", b.Holidays), Hours(b.BalanceAfter ?? 0)])
            .ToList();

    /// <summary>More ideas: the same without a balance.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> IdeaRows(PlannerResult r) =>
        r.Ideas.Select(b => (IReadOnlyList<string>)
            [Range(b.Start, b.End), DaysOff(b.Days), $"{PtoDays(b.PtoDays)} ({Hours(b.PtoHours)})", string.Join(", ", b.Holidays)])
            .ToList();

    /// <summary>The holidays in the 12 months: "Thu, Nov 26, 2026" and the name.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> HolidayRows(PlannerResult r) =>
        r.Holidays.Select(h => (IReadOnlyList<string>)[$"{ShortDate(h.Date)}, {h.Date.Year}", h.Name]).ToList();

    public static IReadOnlyList<string> Notes(PlannerResult r, double hoursPerDay)
    {
        var notes = new List<string>();
        if (hoursPerDay <= 0) return notes;
        if (r.Breaks.Count > 0)
            notes.Add($"Days off include the weekends and holidays inside each break; each PTO day uses {Hours(hoursPerDay)}.");
        notes.Add($"Balance on {LongDate(r.End)}: {Hours(r.EndBalance)}, after {Hours(r.Accrued)} added over {PtoText.Paychecks(r.Paydays)}.");
        if (r.LostToCap > 1e-9)
            notes.Add($"The cap keeps {Hours(r.LostToCap)} of PTO from being added, even with these breaks.");
        if (r.Forfeited > 1e-9)
            notes.Add($"{Hours(r.Forfeited)} would be lost at the end of December under your carryover limit. Take more time off before then to use it.");
        return notes;
    }
}
