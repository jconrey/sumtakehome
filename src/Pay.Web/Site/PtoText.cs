using Pay.Core;
using static Pay.Web.Site.NumberText;
using static Pay.Web.Site.OvertimeText;

namespace Pay.Web.Site;

/// <summary>
/// What the PTO page says about a result. Mirror of wwwroot/js/calc/pto-text.js; both are checked against
/// data/test-vectors/pto-text.json. <c>rate</c> is the hourly rate as the engine read it.
/// </summary>
public static class PtoText
{
    /// <summary>"15 days" or "1 day".</summary>
    public static string Days(double d) => Format(d, 2) + (d == 1 ? " day" : " days");

    /// <summary>"26 paychecks" or "1 paycheck".</summary>
    public static string Paychecks(double n) => Format(n, 0) + (n == 1 ? " paycheck" : " paychecks");

    /// <summary>Hours, with days in parentheses when the workday length is known: "120 hours (15 days)".</summary>
    public static string HoursAndDays(double hours, double? days) => days is { } d ? $"{Hours(hours)} ({Days(d)})" : Hours(hours);

    public static string AnswerText(PtoResult r)
    {
        if (r.YearlyHours <= 0)
            return "Enter the paid time off you earn, as a yearly allowance or hours per hours worked, to see what each paycheck adds.";
        var text = $"You earn {Hours(r.PerPaycheck)} of PTO each paycheck, {HoursAndDays(r.YearlyHours, r.YearlyDays)} a year.";
        if (r.Paychecks > 0)
        {
            text += r.Capped
                ? $" In {Paychecks(r.Paychecks)} your balance would be {HoursAndDays(r.Balance, r.BalanceDays)}, held there by the cap of {Hours(r.Cap)}."
                : $" In {Paychecks(r.Paychecks)} your balance would be {HoursAndDays(r.Balance, r.BalanceDays)}.";
        }
        return text;
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(PtoResult r, double rate, PayFrequency frequency)
    {
        List<(string, string)> lines =
        [
            ("PTO earned a year", HoursAndDays(r.YearlyHours, r.YearlyDays)),
            (PaycheckLabel(frequency), Hours(r.PerPaycheck)),
            (r.Paychecks > 0 ? $"Balance after {Paychecks(r.Paychecks)}" : "Balance now", HoursAndDays(r.Balance, r.BalanceDays)),
        ];
        if (rate > 0)
        {
            lines.Add(($"Balance at {Rate(rate)} an hour", Money(r.Value)));
            lines.Add(($"A year's PTO at {Rate(rate)} an hour", Money(r.YearlyValue)));
        }
        return lines;
    }

    public static IReadOnlyList<string> Notes(PtoResult r, TaxTables t)
    {
        var notes = new List<string>();
        if (r.HoursWorkedPerYear is { } worked && worked > 0)
        {
            notes.Add($"Based on {Hours(worked)} worked a year: your hours a week × {Format(t.PayPeriods[PayFrequency.Weekly], 0)} weeks.");
        }
        if (r.Cap > 0)
        {
            if (r.StartBalance >= r.Cap)
                notes.Add($"Your balance is already at or over the cap of {Hours(r.Cap)}, so no more PTO is added until it drops below.");
            else if (r.PaychecksToCap is { } n)
                notes.Add(r.Capped
                    ? $"Your balance reaches the cap of {Hours(r.Cap)} after {Paychecks(n)} and stops there."
                    : $"At this rate your balance reaches the cap of {Hours(r.Cap)} after {Paychecks(n)}.");
        }
        return notes;
    }
}
