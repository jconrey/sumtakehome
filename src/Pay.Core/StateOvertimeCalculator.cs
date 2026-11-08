using System.Text.Json;

namespace Pay.Core;

/// <summary>
/// A state's daily overtime rule, from data/tax/&lt;year&gt;/state-overtime.json. Overtime after
/// <see cref="DailyOvertimeAfter"/> hours in a workday, double time after <see cref="DailyDoubleTimeAfter"/>; on the
/// seventh consecutive day of work in the workweek, overtime from the first hour and double time after
/// <see cref="SeventhDayDoubleTimeAfter"/>; and overtime for regular hours over <see cref="WeeklyRegularHours"/>.
/// Cite, WeeklyCite and the sources are for pages to quote.
/// </summary>
public sealed record StateOvertimeRule(
    string Name,
    string Source,
    string Cite,
    double DailyOvertimeAfter,
    double DailyDoubleTimeAfter,
    double SeventhDayDoubleTimeAfter,
    double OvertimeMultiplier,
    double DoubleTimeMultiplier,
    double WeeklyRegularHours,
    string WeeklySource,
    string WeeklyCite,
    double WorkdayHours,
    int WorkweekDays)
{
    public static StateOvertimeRule From(JsonElement e)
    {
        var weekly = e.GetProperty("weekly");
        return new StateOvertimeRule(
            e.GetProperty("name").GetString()!,
            e.GetProperty("source").GetString()!,
            e.GetProperty("cite").GetString()!,
            e.GetProperty("dailyOvertimeAfter").GetDouble(),
            e.GetProperty("dailyDoubleTimeAfter").GetDouble(),
            e.GetProperty("seventhDayDoubleTimeAfter").GetDouble(),
            e.GetProperty("overtimeMultiplier").GetDouble(),
            e.GetProperty("doubleTimeMultiplier").GetDouble(),
            weekly.GetProperty("regularHours").GetDouble(),
            weekly.GetProperty("source").GetString()!,
            weekly.GetProperty("cite").GetString()!,
            e.GetProperty("workday").GetProperty("hours").GetDouble(),
            e.GetProperty("workweek").GetProperty("days").GetInt32());
    }
}

/// <param name="Rate">Hourly rate.</param>
/// <param name="Days">Hours worked on each day of one workweek, in order from its first day. Missing days are zero.</param>
public sealed record StateOvertimeInput(double Rate, IReadOnlyList<double> Days);

/// <summary>One workday's hours by pay rate, before weekly overtime moves any regular hours to overtime.</summary>
public sealed record DayHours(double Regular, double Overtime, double DoubleTime);

/// <summary>
/// One workweek under a state's daily overtime rule. RegularPay + OvertimePay + DoubleTimePay = WeeklyPay exactly.
/// SeventhDay is true when every day of the workweek had hours, so the last one is the seventh consecutive day.
/// FederalPay is the same week under the federal weekly rule alone; StateExtra is what the state rule adds.
/// </summary>
public sealed record StateOvertimeResult(
    double HoursWorked,
    bool SeventhDay,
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
/// Daily overtime for one workweek, as California's Labor Commissioner describes it: each workday's hours are split
/// into regular, overtime and double time; the seventh consecutive day of work in the workweek pays overtime from the
/// first hour; then regular hours over the weekly limit become overtime (hours already paid as daily overtime don't
/// count again toward it). Each day is capped at the hours in a workday. The week's pay, its overtime part and its
/// double-time part are each rounded to the cent.
/// Mirror: src/Pay.Web/wwwroot/js/calc/state-overtime.js. Both are checked against
/// data/test-vectors/california-overtime.json.
/// </summary>
public static class StateOvertimeCalculator
{
    public static StateOvertimeResult Calculate(StateOvertimeInput input, StateOvertimeRule rule, TaxTables t)
    {
        var rate = Units.NonNegative(input.Rate);
        var days = Enumerable.Range(0, rule.WorkweekDays)
            .Select(i => i < input.Days.Count ? Math.Min(Units.NonNegative(input.Days[i]), rule.WorkdayHours) : 0)
            .ToList();
        var seventh = days.All(h => h > 0);

        var perDay = new List<DayHours>();
        double dailyOt = 0, dailyDt = 0, seventhOt = 0, seventhDt = 0;
        for (var i = 0; i < days.Count; i++)
        {
            var h = days[i];
            if (seventh && i == days.Count - 1)
            {
                seventhOt = Math.Min(h, rule.SeventhDayDoubleTimeAfter);
                seventhDt = Math.Max(0, h - rule.SeventhDayDoubleTimeAfter);
                perDay.Add(new DayHours(0, seventhOt, seventhDt));
                continue;
            }
            var ot = Math.Min(Math.Max(0, h - rule.DailyOvertimeAfter), rule.DailyDoubleTimeAfter - rule.DailyOvertimeAfter);
            var dt = Math.Max(0, h - rule.DailyDoubleTimeAfter);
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
        var dtRate = rate * rule.DoubleTimeMultiplier;
        var otExact = otRate * overtimeHours;
        var dtExact = dtRate * doubleHours;
        var weekly = Round(rate * regularHours + otExact + dtExact);
        var otPay = Round(otExact);
        var dtPay = Round(dtExact);
        var regularPay = Round(weekly - otPay - dtPay);
        var federal = Round(rate * Math.Min(hours, t.OvertimeWeeklyHours)
            + rate * t.OvertimeMultiplier * Math.Max(0, hours - t.OvertimeWeeklyHours));

        List<TraceStep> trace =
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
        ];
        return new StateOvertimeResult(hours, seventh, perDay, regularHours, overtimeHours, doubleHours, weeklyOt,
            otRate, dtRate, regularPay, otPay, dtPay, weekly, federal, Round(weekly - federal), trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
