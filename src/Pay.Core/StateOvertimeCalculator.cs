using System.Text.Json;

namespace Pay.Core;

/// <summary>
/// A state's daily overtime rule, from data/tax/&lt;year&gt;/state-overtime.json. Overtime after
/// <see cref="DailyOvertimeAfter"/> hours in a workday and for regular hours over <see cref="WeeklyRegularHours"/>
/// (hours already paid as daily overtime don't count again). California also has double time after
/// <see cref="DailyDoubleTimeAfter"/> and a seventh-day rule (overtime from the first hour, double time after
/// <see cref="SeventhDayDoubleTimeAfter"/>); both are null for states without them. Nevada pays daily overtime only
/// below <see cref="DailyRateLimit"/> an hour. The cites and sources are for pages to quote.
/// </summary>
public sealed record StateOvertimeRule(
    string Name,
    string Source,
    string Cite,
    double DailyOvertimeAfter,
    double? DailyDoubleTimeAfter,
    double? SeventhDayDoubleTimeAfter,
    double OvertimeMultiplier,
    double? DoubleTimeMultiplier,
    double WeeklyRegularHours,
    string WeeklySource,
    string WeeklyCite,
    double WorkdayHours,
    int WorkweekDays,
    string WorkdaySource,
    string WorkdayCite,
    string WorkweekSource,
    string WorkweekCite,
    double? DailyRateLimit = null,
    string? DailyRateLimitSource = null,
    string? DailyRateLimitCite = null,
    string? CoverageSource = null,
    string? CoverageCite = null)
{
    /// <summary>True for a rule with daily double time (California).</summary>
    public bool HasDoubleTime => DailyDoubleTimeAfter is not null;

    public static StateOvertimeRule From(JsonElement e)
    {
        var weekly = e.GetProperty("weekly");
        var workday = e.GetProperty("workday");
        var workweek = e.GetProperty("workweek");
        static double? Optional(JsonElement o, string name) => o.TryGetProperty(name, out var v) ? v.GetDouble() : null;
        JsonElement? limit = e.TryGetProperty("dailyRateLimit", out var l) ? l : null;
        JsonElement? coverage = e.TryGetProperty("coverage", out var c) ? c : null;
        return new StateOvertimeRule(
            e.GetProperty("name").GetString()!,
            e.GetProperty("source").GetString()!,
            e.GetProperty("cite").GetString()!,
            e.GetProperty("dailyOvertimeAfter").GetDouble(),
            Optional(e, "dailyDoubleTimeAfter"),
            Optional(e, "seventhDayDoubleTimeAfter"),
            e.GetProperty("overtimeMultiplier").GetDouble(),
            Optional(e, "doubleTimeMultiplier"),
            weekly.GetProperty("regularHours").GetDouble(),
            weekly.GetProperty("source").GetString()!,
            weekly.GetProperty("cite").GetString()!,
            workday.GetProperty("hours").GetDouble(),
            workweek.GetProperty("days").GetInt32(),
            workday.GetProperty("source").GetString()!,
            workday.GetProperty("cite").GetString()!,
            workweek.GetProperty("source").GetString()!,
            workweek.GetProperty("cite").GetString()!,
            limit?.GetProperty("rate").GetDouble(),
            limit?.GetProperty("source").GetString(),
            limit?.GetProperty("cite").GetString(),
            coverage?.GetProperty("source").GetString(),
            coverage?.GetProperty("cite").GetString());
    }
}

/// <param name="Rate">Hourly rate.</param>
/// <param name="Days">Hours worked on each day of one workweek, in order from its first day. Missing days are zero.</param>
public sealed record StateOvertimeInput(double Rate, IReadOnlyList<double> Days);

/// <summary>One workday's hours by pay rate, before weekly overtime moves any regular hours to overtime.</summary>
public sealed record DayHours(double Regular, double Overtime, double DoubleTime);

/// <summary>
/// One workweek under a state's daily overtime rule. RegularPay + OvertimePay + DoubleTimePay = WeeklyPay exactly.
/// SeventhDay is true when the rule has a seventh-day rule and every day of the workweek had hours, so the last one is
/// the seventh consecutive day. DailyOvertimeApplies is false when the hourly rate is at or above the rule's
/// DailyRateLimit (Nevada), so only weekly overtime counts.
/// FederalPay is the same week under the federal weekly rule alone; StateExtra is what the state rule adds.
/// </summary>
public sealed record StateOvertimeResult(
    double HoursWorked,
    bool SeventhDay,
    bool DailyOvertimeApplies,
    IReadOnlyList<DayHours> Days,
    double RegularHours,
    double OvertimeHours,
    double DoubleTimeHours,
    double WeeklyOvertimeHours,
    double OvertimeRate,
    double DoubleTimeRate,
    double RegularPay,
    double OvertimePay,
    double DoubleTimePay,
    double WeeklyPay,
    double FederalPay,
    double StateExtra,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Daily overtime for one workweek: each workday's hours are split into regular, overtime and (California) double
/// time; California's seventh consecutive day of work in the workweek pays overtime from the first hour; then regular
/// hours over the weekly limit become overtime (hours already paid as daily overtime don't count again toward it, the
/// same as paying whichever of daily and weekly overtime is more). Each day is capped at the hours in a workday. The
/// week's pay, its overtime part and its double-time part are each rounded to the cent. Rules with double time trace
/// as dailyot.*, the rest as dayot.* (no double-time or seventh-day steps).
/// Mirror: src/Pay.Web/wwwroot/js/calc/state-overtime.js. Both are checked against
/// data/test-vectors/california-overtime.json and state-overtime.json.
/// </summary>
public static class StateOvertimeCalculator
{
    public static StateOvertimeResult Calculate(StateOvertimeInput input, StateOvertimeRule rule, TaxTables t)
    {
        var rate = Units.NonNegative(input.Rate);
        var days = Enumerable.Range(0, rule.WorkweekDays)
            .Select(i => i < input.Days.Count ? Math.Min(Units.NonNegative(input.Days[i]), rule.WorkdayHours) : 0)
            .ToList();
        var seventh = rule.SeventhDayDoubleTimeAfter is not null && days.All(h => h > 0);
        var dailyApplies = rule.DailyRateLimit is not { } limit || rate < limit;
        var doubleAfter = rule.DailyDoubleTimeAfter ?? double.PositiveInfinity;

        var perDay = new List<DayHours>();
        double dailyOt = 0, dailyDt = 0, seventhOt = 0, seventhDt = 0;
        for (var i = 0; i < days.Count; i++)
        {
            var h = days[i];
            if (seventh && i == days.Count - 1)
            {
                var after = rule.SeventhDayDoubleTimeAfter!.Value;
                seventhOt = Math.Min(h, after);
                seventhDt = Math.Max(0, h - after);
                perDay.Add(new DayHours(0, seventhOt, seventhDt));
                continue;
            }
            if (!dailyApplies)
            {
                perDay.Add(new DayHours(h, 0, 0));
                continue;
            }
            var ot = Math.Min(Math.Max(0, h - rule.DailyOvertimeAfter), doubleAfter - rule.DailyOvertimeAfter);
            var dt = Math.Max(0, h - doubleAfter);
            dailyOt += ot;
            dailyDt += dt;
            perDay.Add(new DayHours(Math.Min(h, rule.DailyOvertimeAfter), ot, dt));
        }

        var hours = days.Sum();
        var dailyRegular = perDay.Sum(d => d.Regular);
        var weeklyOt = Math.Max(0, dailyRegular - rule.WeeklyRegularHours);
        var regularHours = dailyRegular - weeklyOt;
        var overtimeHours = dailyOt + seventhOt + weeklyOt;
        var doubleHours = dailyDt + seventhDt;
        var otRate = rate * rule.OvertimeMultiplier;
        var dtRate = rate * (rule.DoubleTimeMultiplier ?? 0);
        var otExact = otRate * overtimeHours;
        var dtExact = dtRate * doubleHours;
        var weekly = Round(rate * regularHours + otExact + dtExact);
        var otPay = Round(otExact);
        var dtPay = Round(dtExact);
        var regularPay = Round(weekly - otPay - dtPay);
        var federal = Round(rate * Math.Min(hours, t.OvertimeWeeklyHours)
            + rate * t.OvertimeMultiplier * Math.Max(0, hours - t.OvertimeWeeklyHours));

        List<TraceStep> trace = rule.HasDoubleTime
            ?
            [
                new("dailyot.hoursWorked", hours, null),
                new("dailyot.dailyOvertime", dailyOt, rule.Source),
                new("dailyot.dailyDoubleTime", dailyDt, rule.Source),
                new("dailyot.seventhDayOvertime", seventhOt, rule.Source),
                new("dailyot.seventhDayDoubleTime", seventhDt, rule.Source),
                new("dailyot.weeklyOvertime", weeklyOt, rule.WeeklySource),
                new("dailyot.regularHours", regularHours, null),
                new("dailyot.overtimeHours", overtimeHours, null),
                new("dailyot.doubleTimeHours", doubleHours, null),
                new("dailyot.overtimeRate", otRate, rule.Source),
                new("dailyot.doubleTimeRate", dtRate, rule.Source),
                new("dailyot.regularPay", regularPay, null),
                new("dailyot.overtimePay", otPay, null),
                new("dailyot.doubleTimePay", dtPay, null),
                new("dailyot.weeklyPay", weekly, null),
                new("dailyot.federalPay", federal, "dol-overtime"),
            ]
            :
            [
                new("dayot.hoursWorked", hours, null),
                new("dayot.dailyOvertime", dailyOt, rule.Source),
                new("dayot.weeklyOvertime", weeklyOt, rule.WeeklySource),
                new("dayot.regularHours", regularHours, null),
                new("dayot.overtimeHours", overtimeHours, null),
                new("dayot.overtimeRate", otRate, rule.Source),
                new("dayot.regularPay", regularPay, null),
                new("dayot.overtimePay", otPay, null),
                new("dayot.weeklyPay", weekly, null),
                new("dayot.federalPay", federal, "dol-overtime"),
            ];
        return new StateOvertimeResult(hours, seventh, dailyApplies, perDay, regularHours, overtimeHours, doubleHours,
            weeklyOt, otRate, dtRate, regularPay, otPay, dtPay, weekly, federal, Round(weekly - federal), trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
