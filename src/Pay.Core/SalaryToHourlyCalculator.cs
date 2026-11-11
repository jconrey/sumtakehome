namespace Pay.Core;

/// <summary>What one entered amount of pay covers: an hour, a week, two weeks, half a month, a month or a year.</summary>
public enum PayPer
{
    Hour,
    Week,
    Biweekly,
    Semimonthly,
    Month,
    Year
}

/// <param name="Amount">Pay before taxes, for the period <paramref name="Per"/> names.</param>
/// <param name="Per">What the amount covers.</param>
/// <param name="HoursPerWeek">Hours the pay covers in a week worked.</param>
/// <param name="UnpaidWeeks">Weeks off without pay in a year (paid time off doesn't count here).</param>
public sealed record SalaryToHourlyInput(double Amount, PayPer Per, double HoursPerWeek, double UnpaidWeeks = 0);

/// <summary>
/// The same pay as an hourly rate and per week, paycheck and year, each rounded to the cent from the unrounded yearly
/// pay. HourlyRate is null when there are no hours to divide by. Weekly to monthly figures spread the year's pay over
/// every week or paycheck of the year; WorkedWeekPay is what a week worked pays. Trace lists every step.
/// </summary>
public sealed record SalaryToHourlyResult(
    double Amount,
    PayPer Per,
    double HoursPerWeek,
    double UnpaidWeeks,
    double WeeksWorked,
    double HoursPerYear,
    double? HourlyRate,
    double WeeklyPay,
    double BiweeklyPay,
    double SemimonthlyPay,
    double MonthlyPay,
    double YearlyPay,
    double WorkedWeekPay,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Salary to hourly and back. A salary becomes an hourly rate the way 29 CFR 778.113 finds a salaried employee's
/// regular rate: reduced to its weekly equivalent (pay × paychecks in a year ÷ weeks in a year: "multiplying by 12 ...
/// and dividing by 52"), then divided by the hours it pays for. Weeks and paychecks in a year come from
/// <see cref="TaxTables.PayPeriods"/> (IRS Publication 15-T). An hourly rate becomes yearly pay as rate × hours per
/// week × weeks worked. Unpaid weeks off shorten the weeks worked; with none, this is exactly the regulation's method.
/// Only the outputs are rounded, to the cent (the regulation's own example rounds $9.375 to $9.38).
/// Mirror: src/Pay.Web/wwwroot/js/calc/salary-to-hourly.js. Both are checked against
/// data/test-vectors/salary-to-hourly.json.
/// </summary>
public static class SalaryToHourlyCalculator
{
    public static SalaryToHourlyResult Calculate(SalaryToHourlyInput input, TaxTables t)
    {
        var weeks = (double)t.PayPeriods[PayFrequency.Weekly];
        var amount = Units.NonNegative(input.Amount);
        var hours = Units.NonNegative(input.HoursPerWeek);
        var unpaid = Math.Min(Units.NonNegative(input.UnpaidWeeks), weeks);
        var weeksWorked = weeks - unpaid;
        var hoursPerYear = hours * weeksWorked;

        double yearlyExact;
        double? hourlyExact;
        if (input.Per == PayPer.Hour)
        {
            yearlyExact = amount * hoursPerYear;
            hourlyExact = amount;
        }
        else
        {
            yearlyExact = amount * PeriodsPerYear(input.Per, t);
            hourlyExact = hoursPerYear > 0 ? yearlyExact / hoursPerYear : null;
        }

        var hourly = hourlyExact is { } h ? Round(h) : (double?)null;
        var weekly = Round(yearlyExact / weeks);
        var biweekly = Round(yearlyExact / t.PayPeriods[PayFrequency.Biweekly]);
        var semimonthly = Round(yearlyExact / t.PayPeriods[PayFrequency.Semimonthly]);
        var monthly = Round(yearlyExact / t.PayPeriods[PayFrequency.Monthly]);
        var yearly = Round(yearlyExact);
        var workedWeek = weeksWorked > 0 ? Round(yearlyExact / weeksWorked) : 0;

        List<TraceStep> trace =
        [
            new("salaryhourly.hoursPerYear", hoursPerYear, "p15t"),
            new("salaryhourly.yearlyPay", yearly, null),
            new("salaryhourly.hourlyRate", hourly ?? 0, "cfr-778-113"),
            new("salaryhourly.weeklyPay", weekly, "p15t"),
            new("salaryhourly.biweeklyPay", biweekly, "p15t"),
            new("salaryhourly.semimonthlyPay", semimonthly, "p15t"),
            new("salaryhourly.monthlyPay", monthly, "p15t"),
        ];
        if (unpaid > 0) trace.Add(new("salaryhourly.workedWeekPay", workedWeek, null));

        return new SalaryToHourlyResult(amount, input.Per, hours, unpaid, weeksWorked, hoursPerYear, hourly,
            weekly, biweekly, semimonthly, monthly, yearly, workedWeek, trace);
    }

    /// <summary>How many times a year the amount is paid: once a year, or the Pub 15-T pay periods.</summary>
    public static int PeriodsPerYear(PayPer per, TaxTables t) => per switch
    {
        PayPer.Week => t.PayPeriods[PayFrequency.Weekly],
        PayPer.Biweekly => t.PayPeriods[PayFrequency.Biweekly],
        PayPer.Semimonthly => t.PayPeriods[PayFrequency.Semimonthly],
        PayPer.Month => t.PayPeriods[PayFrequency.Monthly],
        PayPer.Year => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(per), "An hourly rate has no fixed number of payments a year."),
    };

    /// <summary>The query-string name for each period ("year", "month", "hour").</summary>
    public static string Key(PayPer per) => per switch
    {
        PayPer.Hour => "hour",
        PayPer.Week => "week",
        PayPer.Biweekly => "biweekly",
        PayPer.Semimonthly => "semimonthly",
        PayPer.Month => "month",
        _ => "year",
    };

    /// <summary>A period from its query-string name; anything else is a year (the page's default).</summary>
    public static PayPer Parse(string? key) => key switch
    {
        "hour" => PayPer.Hour,
        "week" => PayPer.Week,
        "biweekly" => PayPer.Biweekly,
        "semimonthly" => PayPer.Semimonthly,
        "month" => PayPer.Month,
        _ => PayPer.Year,
    };

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
