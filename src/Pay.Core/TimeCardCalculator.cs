using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pay.Core;

/// <summary>
/// Federal rules for adding up hours worked, from data/tax/&lt;year&gt;/time-card.json: the clock-rounding increments
/// 29 CFR 785.48(b) accepts, the 7-day workweek (778.105), the rule that each workweek stands alone (778.104), and the
/// 30 minutes that ordinarily make a meal period (785.19). The cites are for pages to quote.
/// </summary>
public sealed record TimeCardRules(
    IReadOnlyList<int> RoundingMinutes,
    string RoundingSource,
    string RoundingCite,
    int WorkweekDays,
    string WorkweekSource,
    string WorkweekCite,
    string WeekStandsAloneSource,
    string WeekStandsAloneCite,
    string RestBreakSource,
    string RestBreakCite,
    double MealBreakMinutes,
    string MealBreakSource,
    string MealBreakCite)
{
    public static TimeCardRules From(JsonElement e)
    {
        var rounding = e.GetProperty("rounding");
        var workweek = e.GetProperty("workweek");
        var alone = e.GetProperty("weekStandsAlone");
        var rest = e.GetProperty("restBreak");
        var meal = e.GetProperty("mealBreak");
        return new TimeCardRules(
            rounding.GetProperty("minutes").EnumerateArray().Select(m => m.GetInt32()).ToList(),
            rounding.GetProperty("source").GetString()!,
            rounding.GetProperty("cite").GetString()!,
            workweek.GetProperty("days").GetInt32(),
            workweek.GetProperty("source").GetString()!,
            workweek.GetProperty("cite").GetString()!,
            alone.GetProperty("source").GetString()!,
            alone.GetProperty("cite").GetString()!,
            rest.GetProperty("source").GetString()!,
            rest.GetProperty("cite").GetString()!,
            meal.GetProperty("minutes").GetDouble(),
            meal.GetProperty("source").GetString()!,
            meal.GetProperty("cite").GetString()!);
    }
}

/// <summary>One day as typed: clock-in and clock-out ("HH:MM", 24-hour, as an HTML time input sends it) and unpaid break minutes.</summary>
public sealed record TimeCardDay(string? In, string? Out, double BreakMinutes);

/// <param name="Rate">Hourly rate; zero for hours only.</param>
/// <param name="RoundMinutes">Round clock times to the nearest this many minutes; anything not in the rules means no rounding.</param>
/// <param name="Weeks">1 or 2 (anything else is 1).</param>
/// <param name="Days">Each day from the first day of the workweek. Missing days are blank; days past the weeks are ignored.</param>
public sealed record TimeCardInput(double Rate, int RoundMinutes, int Weeks, IReadOnlyList<TimeCardDay> Days);

/// <summary>
/// One day's result. Worked is true when both times are valid; Incomplete when exactly one is. InMinutes and OutMinutes
/// are the times used (after rounding), in minutes from the day's midnight; OutMinutes is over 1440 for a shift past
/// midnight (Overnight). ShortBreak flags an unpaid break under the rules' meal-period minutes.
/// </summary>
public sealed record TimeCardDayResult(
    bool Worked, bool Incomplete, bool Overnight, double? InMinutes, double? OutMinutes, double Minutes, bool ShortBreak);

/// <summary>
/// A time card's hours and pay. WeekMinutes has one entry per week. RegularPay + OvertimePay = TotalPay exactly; all
/// are zero without a rate. Trace lists every step.
/// </summary>
public sealed record TimeCardResult(
    int Weeks,
    int RoundMinutes,
    IReadOnlyList<TimeCardDayResult> Days,
    IReadOnlyList<double> WeekMinutes,
    double TotalMinutes,
    double HoursWorked,
    double RegularHours,
    double OvertimeHours,
    double OvertimeRate,
    double RegularPay,
    double OvertimePay,
    double TotalPay,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Hours worked from clock-in and clock-out times, less unpaid breaks, for one or two workweeks, and the pay for them
/// with federal overtime (<see cref="TaxTables.OvertimeMultiplier"/> after <see cref="TaxTables.OvertimeWeeklyHours"/>
/// hours) figured for each workweek on its own (29 CFR 778.104). A clock-out earlier than the clock-in ran past
/// midnight. Optional rounding takes each clock time to the nearest 5, 6 or 15 minutes (29 CFR 785.48(b)), a midpoint
/// rounding up with RoundHalfUp. Overtime pay and total pay are each rounded to the cent; regular pay is the rest.
/// Mirror: src/Pay.Web/wwwroot/js/calc/time-card.js. Both are checked against data/test-vectors/time-card.json.
/// </summary>
public static partial class TimeCardCalculator
{
    public const int DayMinutes = 24 * 60;

    [GeneratedRegex(@"^(\d{1,2}):(\d{2})(?::\d{2})?$")]
    private static partial Regex ClockPattern();

    /// <summary>"HH:MM" (seconds ignored) as minutes after midnight, or null when blank or not a valid time.</summary>
    public static int? ParseClock(string? s)
    {
        var m = ClockPattern().Match((s ?? "").Trim());
        if (!m.Success) return null;
        var h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var min = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        return h <= 23 && min <= 59 ? h * 60 + min : null;
    }

    public static TimeCardResult Calculate(TimeCardInput input, TaxTables t)
    {
        var rules = t.TimeCard;
        var rate = Units.NonNegative(input.Rate);
        var increment = rules.RoundingMinutes.Contains(input.RoundMinutes) ? input.RoundMinutes : 0;
        var weeks = input.Weeks == 2 ? 2 : 1;
        var count = weeks * rules.WorkweekDays;
        var days = Enumerable.Range(0, count)
            .Select(i => Day(i < input.Days.Count ? input.Days[i] : null, increment, rules))
            .ToList();
        var weekMinutes = Enumerable.Range(0, weeks)
            .Select(w => days.Skip(w * rules.WorkweekDays).Take(rules.WorkweekDays).Sum(d => d.Minutes))
            .ToList();
        var total = weekMinutes.Sum();
        var limit = t.OvertimeWeeklyHours * 60;
        var overtimeMinutes = weekMinutes.Sum(m => Math.Max(0, m - limit));
        var hours = total / 60;
        var overtimeHours = overtimeMinutes / 60;
        var regularHours = (total - overtimeMinutes) / 60;
        var overtimeRate = rate * t.OvertimeMultiplier;
        var overtimeExact = overtimeRate * overtimeHours;
        var totalPay = Round(rate * regularHours + overtimeExact);
        var overtimePay = Round(overtimeExact);
        var regularPay = Round(totalPay - overtimePay);

        List<TraceStep> trace =
        [
            new("timecard.hoursWorked", hours, null),
            new("timecard.overtimeHours", overtimeHours, "dol-overtime"),
            new("timecard.regularHours", regularHours, null),
            new("timecard.overtimeRate", overtimeRate, "dol-overtime"),
            new("timecard.regularPay", regularPay, null),
            new("timecard.overtimePay", overtimePay, "dol-overtime"),
            new("timecard.totalPay", totalPay, null),
        ];
        return new TimeCardResult(weeks, increment, days, weekMinutes, total, hours, regularHours, overtimeHours,
            overtimeRate, regularPay, overtimePay, totalPay, trace);
    }

    private static TimeCardDayResult Day(TimeCardDay? d, int increment, TimeCardRules rules)
    {
        var timeIn = ParseClock(d?.In);
        var timeOut = ParseClock(d?.Out);
        if (timeIn is not { } start || timeOut is not { } end)
        {
            return new TimeCardDayResult(false, timeIn.HasValue != timeOut.HasValue, false, null, null, 0, false);
        }
        var overnight = end < start;
        double inMinutes = start;
        double outMinutes = overnight ? end + DayMinutes : end;
        if (increment > 0)
        {
            inMinutes = PaycheckTaxCalculator.RoundHalfUp(inMinutes / increment, 0) * increment;
            outMinutes = PaycheckTaxCalculator.RoundHalfUp(outMinutes / increment, 0) * increment;
        }
        var breakMinutes = Units.NonNegative(d!.BreakMinutes);
        var minutes = Math.Max(0, outMinutes - inMinutes - breakMinutes);
        return new TimeCardDayResult(true, false, overnight, inMinutes, outMinutes, minutes,
            breakMinutes > 0 && breakMinutes < rules.MealBreakMinutes);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
