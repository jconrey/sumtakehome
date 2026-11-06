using Pay.Core;
using static Pay.Web.Site.NumberText;

namespace Pay.Web.Site;

/// <summary>
/// What the overtime page says about a result. Mirror of wwwroot/js/calc/overtime-text.js; both are checked against
/// data/test-vectors/overtime-text.json.
/// </summary>
public static class OvertimeText
{
    /// <summary>"40 hours" or "1 hour".</summary>
    public static string Hours(double h) => Format(h, 2) + (h == 1 ? " hour" : " hours");

    /// <summary>An hourly rate: dollars and cents, or to a tenth of a cent when the overtime rate has one ($33.555).</summary>
    public static string Rate(double v) =>
        Math.Abs(v * 100 - Math.Round(v * 100)) < 1e-6 ? Money(v) : "$" + Format(v, 3);

    /// <summary>"time and a half", "double time" or "1.75×".</summary>
    public static string MultipleText(double m) => m switch
    {
        1.5 => "time and a half",
        2 => "double time",
        _ => Format(m, 2) + "×",
    };

    public static string PaycheckLabel(PayFrequency f) => f switch
    {
        PayFrequency.Biweekly => "Per paycheck (every two weeks)",
        PayFrequency.Semimonthly => "Per paycheck (twice a month)",
        PayFrequency.Monthly => "Per paycheck (monthly)",
        _ => "Per paycheck (weekly)",
    };

    public static string AnswerText(OvertimeResult r, double rate, TaxTables t)
    {
        var worked = Hours(r.RegularHours + r.OvertimeHours);
        return r.OvertimeHours > 0
            ? $"{worked} at {Rate(rate)} an hour: {Hours(r.RegularHours)} regular and {Hours(r.OvertimeHours)} of overtime at {Rate(r.OvertimeRate)} an hour ({MultipleText(r.Multiplier)})."
            : $"{worked} at {Rate(rate)} an hour, with no overtime: it starts after {Hours(t.OvertimeWeeklyHours)} in a workweek.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(OvertimeResult r, double rate, PayFrequency f, TaxTables t) =>
    [
        ($"Regular pay ({Hours(r.RegularHours)} × {Rate(rate)})", Money(r.RegularPay)),
        ($"Overtime pay ({Hours(r.OvertimeHours)} × {Rate(r.OvertimeRate)})", Money(r.OvertimePay)),
        ("Pay for the week", Money(r.WeeklyPay)),
        (PaycheckLabel(f), Money(r.PerPaycheck)),
        ($"Per year ({Format(t.PayPeriods[PayFrequency.Weekly], 0)} weeks)", Money(r.YearlyPay)),
    ];

    public static IReadOnlyList<string> Notes(OvertimeResult r, TaxTables t)
    {
        var notes = new List<string>();
        if (r.OvertimeHours > 0)
        {
            notes.Add($"{Money(r.OvertimePremium)} of the overtime pay is the extra over your regular rate"
                + (r.Multiplier == 1.5 ? ", the “half” in time and a half." : "."));
        }
        if (r.Multiplier > t.OvertimeMultiplier)
        {
            notes.Add($"Federal law requires at least {MultipleText(t.OvertimeMultiplier)}; more, such as double time, comes from your employer, a union contract or state law.");
        }
        if (r.AverageHourly is { } avg)
        {
            notes.Add($"That averages {Money(avg)} for every hour worked.");
        }
        return notes;
    }
}
