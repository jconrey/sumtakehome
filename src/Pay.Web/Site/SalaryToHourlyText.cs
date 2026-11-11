using Pay.Core;
using static Pay.Web.Site.NumberText;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What the salary to hourly page says about a result. Mirror of wwwroot/js/calc/salary-to-hourly-text.js; both are
/// checked against data/test-vectors/salary-to-hourly-text.json.
/// </summary>
public static class SalaryToHourlyText
{
    /// <summary>"a year", "an hour", "every two weeks".</summary>
    public static string PerText(PayPer per) => per switch
    {
        PayPer.Hour => "an hour",
        PayPer.Week => "a week",
        PayPer.Biweekly => "every two weeks",
        PayPer.Semimonthly => "twice a month",
        PayPer.Month => "a month",
        _ => "a year",
    };

    /// <summary>"50 weeks" or "1 week".</summary>
    public static string Weeks(double w) => Format(w, 2) + (w == 1 ? " week" : " weeks");

    /// <summary>The big number: yearly pay for an hourly rate, the hourly rate for any other pay.</summary>
    public static (string Label, string Value) Primary(SalaryToHourlyResult r) => r.Per == PayPer.Hour
        ? ("Yearly salary, before taxes", Money(r.YearlyPay))
        : ("Hourly rate, before taxes", r.HourlyRate is { } h ? Money(h) : "—");

    public static string AnswerText(SalaryToHourlyResult r)
    {
        if (r.Amount <= 0) return "Enter your pay to see it as an hourly rate, a yearly salary and every paycheck.";
        if (r.WeeksWorked <= 0) return "With every week of the year unpaid, there's no yearly pay to convert.";
        if (r.HoursPerYear <= 0)
        {
            return r.Per == PayPer.Hour
                ? "Enter your hours per week to see your yearly pay."
                : "Enter your hours per week to see your hourly rate.";
        }
        var schedule = $"{Hours(r.HoursPerWeek)} a week" + (r.UnpaidWeeks > 0 ? $" for {Weeks(r.WeeksWorked)}" : "");
        return r.Per == PayPer.Hour
            ? $"{Money(r.Amount)} an hour for {schedule} is {Money(r.YearlyPay)} a year ({Hours(r.HoursPerYear)})."
            : $"{Money(r.Amount)} {PerText(r.Per)} for {schedule} is {Money(r.HourlyRate!.Value)} an hour ({Hours(r.HoursPerYear)} a year).";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(SalaryToHourlyResult r) =>
    [
        ("Hourly", r.HourlyRate is { } h ? Money(h) : "—"),
        ("Weekly", Money(r.WeeklyPay)),
        ("Every two weeks", Money(r.BiweeklyPay)),
        ("Twice a month", Money(r.SemimonthlyPay)),
        ("Monthly", Money(r.MonthlyPay)),
        ("Yearly", Money(r.YearlyPay)),
    ];

    public static IReadOnlyList<string> Notes(SalaryToHourlyResult r, TaxTables t)
    {
        var notes = new List<string>();
        if (r.UnpaidWeeks > 0 && r.WeeksWorked > 0 && r.YearlyPay > 0)
        {
            notes.Add($"With {Weeks(r.UnpaidWeeks)} unpaid, the weekly to monthly figures spread the year's pay evenly; a week you work pays {Money(r.WorkedWeekPay)}.");
        }
        if (r.Amount > 0 && r.HoursPerWeek > t.OvertimeWeeklyHours)
        {
            notes.Add($"These figures pay every hour at the same rate. Unless you're exempt, federal law pays the {Hours(r.HoursPerWeek - t.OvertimeWeeklyHours)} over {Format(t.OvertimeWeeklyHours, 2)} each week at time and a half.");
        }
        return notes;
    }
}
