namespace Pay.Core;

/// <summary>How a PTO policy grants time: a yearly allowance, or so many hours per hours worked.</summary>
public enum PtoMethod
{
    PerYear,
    PerHourWorked
}

/// <param name="Method">A yearly allowance, or hours earned per hours worked.</param>
/// <param name="Allowance">PerYear: the yearly allowance, in days or hours.</param>
/// <param name="AllowanceInDays">PerYear: the allowance is in days (× HoursPerDay) rather than hours.</param>
/// <param name="HoursPerDay">Hours in a workday, to turn days into hours and back.</param>
/// <param name="Earn">PerHourWorked: hours of PTO earned...</param>
/// <param name="Per">...for each this many hours worked (1 per 30: Earn 1, Per 30).</param>
/// <param name="HoursPerWeek">PerHourWorked: hours worked in a week.</param>
/// <param name="Frequency">How often the worker is paid; PTO is added each paycheck.</param>
/// <param name="Balance">Hours in the balance now.</param>
/// <param name="Cap">The most the balance may hold, in hours; zero for no cap.</param>
/// <param name="Paychecks">Paychecks to project ahead; a fraction counts down to whole paychecks.</param>
/// <param name="Rate">Hourly pay rate, to value the balance; zero to skip.</param>
public sealed record PtoInput(
    PtoMethod Method, double Allowance, bool AllowanceInDays, double HoursPerDay, double Earn, double Per,
    double HoursPerWeek, PayFrequency Frequency, double Balance, double Cap, double Paychecks, double Rate);

/// <summary>
/// PTO earned and the balance it builds to. Hours are never rounded (no publication says how, and employers differ);
/// the two dollar values are rounded to the cent. HoursWorkedPerYear is null for a yearly allowance; the day figures
/// are null without a workday length; PaychecksToCap is null with no cap, nothing earned or a balance already at the
/// cap. Capped says the cap cut the projected accrual. Trace lists every step.
/// </summary>
public sealed record PtoResult(
    double? HoursWorkedPerYear,
    double YearlyHours,
    double PerPaycheck,
    int PaychecksPerYear,
    double Paychecks,
    double StartBalance,
    double Cap,
    double Accrued,
    double Balance,
    bool Capped,
    int? PaychecksToCap,
    double? YearlyDays,
    double? BalanceDays,
    double Value,
    double YearlyValue,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// The PTO calculator: hours of paid time off earned per paycheck and per year, from a yearly allowance or an accrual
/// per hour worked, and the balance after so many paychecks, stopping at a cap. Federal law requires no paid vacation
/// (<see cref="TaxTables.PaidLeaveCite"/>), so the policy is the reader's; only paychecks and weeks in a year are data
/// (<see cref="TaxTables.PayPeriods"/>, IRS Publication 15-T).
/// Mirror: src/Pay.Web/wwwroot/js/calc/pto.js. Both are checked against data/test-vectors/pto.json.
/// </summary>
public static class PtoCalculator
{
    public static PtoResult Calculate(PtoInput input, TaxTables t)
    {
        var day = Units.NonNegative(input.HoursPerDay);
        var periods = t.PayPeriods[input.Frequency];
        var weeks = t.PayPeriods[PayFrequency.Weekly];
        List<TraceStep> trace = [];
        double? worked = null;
        double yearly;
        if (input.Method == PtoMethod.PerHourWorked)
        {
            var per = Units.NonNegative(input.Per);
            worked = Units.NonNegative(input.HoursPerWeek) * weeks;
            yearly = per > 0 ? worked.Value * Units.NonNegative(input.Earn) / per : 0;
            trace.Add(new("pto.hoursWorked", worked.Value, "p15t"));
            trace.Add(new("pto.earnedHours", yearly, null));
        }
        else
        {
            var allowance = Units.NonNegative(input.Allowance);
            yearly = input.AllowanceInDays ? allowance * day : allowance;
            trace.Add(new("pto.allowanceHours", yearly, null));
        }
        var perPaycheck = yearly / periods;
        trace.Add(new("pto.perPaycheck", perPaycheck, "p15t"));

        var n = Math.Floor(Units.NonNegative(input.Paychecks));
        var start = Units.NonNegative(input.Balance);
        var cap = Units.NonNegative(input.Cap);
        var uncapped = perPaycheck * n;
        var accrued = uncapped;
        var capped = false;
        int? toCap = null;
        if (cap > 0)
        {
            accrued = Math.Max(0, Math.Min(uncapped, cap - start));
            capped = accrued < uncapped;
            // The small allowance keeps an exact whole number of paychecks from rounding up in binary.
            if (start < cap && perPaycheck > 0) toCap = (int)Math.Ceiling((cap - start) / perPaycheck - 1e-9);
        }
        var balance = start + accrued;
        trace.Add(new("pto.accrued", accrued, null));
        trace.Add(new("pto.balance", balance, null));

        var rate = Units.NonNegative(input.Rate);
        var value = PaycheckTaxCalculator.RoundHalfUp(balance * rate, 2);
        var yearlyValue = PaycheckTaxCalculator.RoundHalfUp(yearly * rate, 2);
        if (rate > 0) trace.Add(new("pto.value", value, null));

        return new PtoResult(worked, yearly, perPaycheck, periods, n, start, cap, accrued, balance, capped, toCap,
            day > 0 ? yearly / day : null, day > 0 ? balance / day : null, value, yearlyValue, trace);
    }
}
