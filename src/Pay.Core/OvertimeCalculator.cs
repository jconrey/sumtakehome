namespace Pay.Core;

/// <param name="Rate">Regular hourly rate.</param>
/// <param name="HoursWorked">Hours worked in one workweek.</param>
/// <param name="Frequency">How often the worker is paid, for the per-paycheck figure.</param>
/// <param name="Multiplier">The overtime multiple the employer pays, such as 2 for double time. Null, or anything
/// below the federal multiple, counts as the federal multiple (the law's minimum).</param>
public sealed record OvertimeInput(double Rate, double HoursWorked, PayFrequency Frequency, double? Multiplier = null);

/// <summary>
/// One workweek's pay with overtime. RegularPay + OvertimePay = WeeklyPay exactly. OvertimeRate isn't rounded.
/// OvertimePremium is the extra over straight time for the overtime hours. PerPaycheck and YearlyPay spread the week
/// over the year; AverageHourly is the week's pay over the hours worked (null with no hours). Trace lists every step.
/// </summary>
public sealed record OvertimeResult(
    double RegularHours,
    double OvertimeHours,
    double Multiplier,
    double OvertimeRate,
    double RegularPay,
    double OvertimePay,
    double OvertimePremium,
    double WeeklyPay,
    double PerPaycheck,
    double YearlyPay,
    double? AverageHourly,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Overtime pay for one workweek under the federal rule in the year's data (<see cref="TaxTables.OvertimeWeeklyHours"/>
/// at <see cref="TaxTables.OvertimeMultiplier"/>, from the Department of Labor). The week's pay and its overtime part
/// are each rounded to the cent; per paycheck is the unrounded week × weeks in a year ÷ paychecks, to the cent, which
/// matches the paycheck calculator's gross pay for an hourly employee.
/// Mirror: src/Pay.Web/wwwroot/js/calc/overtime.js. Both are checked against data/test-vectors/overtime.json.
/// </summary>
public static class OvertimeCalculator
{
    public static OvertimeResult Calculate(OvertimeInput input, TaxTables t)
    {
        var rate = Units.NonNegative(input.Rate);
        var hours = Units.NonNegative(input.HoursWorked);
        var multiple = Math.Max(t.OvertimeMultiplier, Units.NonNegative(input.Multiplier ?? 0));
        var weeks = t.PayPeriods[PayFrequency.Weekly];
        var periods = t.PayPeriods[input.Frequency];

        var regularHours = Math.Min(hours, t.OvertimeWeeklyHours);
        var overtimeHours = hours - regularHours;
        var overtimeRate = rate * multiple;
        var overtimeExact = overtimeRate * overtimeHours;
        var weeklyExact = rate * regularHours + overtimeExact;
        var weekly = Round(weeklyExact);
        var overtimePay = Round(overtimeExact);
        var regularPay = Round(weekly - overtimePay);
        var premium = Round(rate * (multiple - 1) * overtimeHours);
        var perPaycheck = Round(weeklyExact * weeks / periods);
        var yearly = Round(weeklyExact * weeks);

        List<TraceStep> trace =
        [
            new("overtime.hoursWorked", hours, null),
            new("overtime.regularHours", regularHours, "dol-overtime"),
            new("overtime.overtimeHours", overtimeHours, "dol-overtime"),
            new("overtime.overtimeRate", overtimeRate, "dol-overtime"),
            new("overtime.regularPay", regularPay, null),
            new("overtime.overtimePay", overtimePay, "dol-overtime"),
            new("overtime.weeklyPay", weekly, null),
            new("overtime.perPaycheck", perPaycheck, "p15t"),
            new("overtime.yearlyPay", yearly, null),
        ];
        return new OvertimeResult(regularHours, overtimeHours, multiple, overtimeRate, regularPay, overtimePay, premium,
            weekly, perPaycheck, yearly, hours > 0 ? weeklyExact / hours : null, trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
