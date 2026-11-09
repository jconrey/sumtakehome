namespace Pay.Core;

/// <param name="Rate">Regular hourly rate.</param>
/// <param name="RegularHours">Hours paid at the regular rate.</param>
/// <param name="OvertimeHours">Hours paid at time and a half.</param>
/// <param name="DoubleTimeHours">Hours paid at double time.</param>
public sealed record DoubleTimeInput(double Rate, double RegularHours, double OvertimeHours, double DoubleTimeHours);

/// <summary>
/// Pay for hours already sorted into regular, time and a half and double time. RegularPay + OvertimePay +
/// DoubleTimePay = TotalPay exactly. The rates aren't rounded; AverageHourly is the unrounded total over the hours
/// (null with no hours). Trace lists every step.
/// </summary>
public sealed record DoubleTimeResult(
    double HoursWorked,
    double RegularHours,
    double OvertimeHours,
    double DoubleTimeHours,
    double OvertimeRate,
    double DoubleTimeRate,
    double RegularPay,
    double OvertimePay,
    double DoubleTimePay,
    double TotalPay,
    double? AverageHourly,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Pay at the regular rate, time and a half and double time for the hours given; it doesn't decide which hours are
/// overtime. Time and a half is the federal multiple (<see cref="TaxTables.OvertimeMultiplier"/>, Department of Labor).
/// Federal law sets no double time (<see cref="TaxTables.DoubleTimeCite"/>), so its multiple is California's
/// ("Double the employee's regular rate of pay", <c>stateOvertime.CA.doubleTimeMultiplier</c>). The total and the two
/// overtime lines are each rounded to the cent; regular pay is the rest, so the lines add up.
/// Mirror: src/Pay.Web/wwwroot/js/calc/double-time.js. Both are checked against data/test-vectors/double-time.json.
/// </summary>
public static class DoubleTimeCalculator
{
    /// <summary>The state whose rule gives the double-time multiple.</summary>
    public const string DoubleTimeState = "CA";

    public static DoubleTimeResult Calculate(DoubleTimeInput input, TaxTables t)
    {
        var rate = Units.NonNegative(input.Rate);
        var regularHours = Units.NonNegative(input.RegularHours);
        var overtimeHours = Units.NonNegative(input.OvertimeHours);
        var doubleHours = Units.NonNegative(input.DoubleTimeHours);
        var hours = regularHours + overtimeHours + doubleHours;
        var overtimeRate = rate * t.OvertimeMultiplier;
        var doubleRate = rate * t.StateOvertime[DoubleTimeState].DoubleTimeMultiplier!.Value;
        var overtimeExact = overtimeRate * overtimeHours;
        var doubleExact = doubleRate * doubleHours;
        var totalExact = rate * regularHours + overtimeExact + doubleExact;
        var total = Round(totalExact);
        var overtimePay = Round(overtimeExact);
        var doublePay = Round(doubleExact);
        var regularPay = Round(total - overtimePay - doublePay);

        List<TraceStep> trace =
        [
            new("doubletime.hoursWorked", hours, null),
            new("doubletime.overtimeRate", overtimeRate, "dol-overtime"),
            new("doubletime.doubleTimeRate", doubleRate, "dir-overtime"),
            new("doubletime.regularPay", regularPay, null),
            new("doubletime.overtimePay", overtimePay, "dol-overtime"),
            new("doubletime.doubleTimePay", doublePay, "dir-overtime"),
            new("doubletime.totalPay", total, null),
        ];
        return new DoubleTimeResult(hours, regularHours, overtimeHours, doubleHours, overtimeRate, doubleRate,
            regularPay, overtimePay, doublePay, total, hours > 0 ? totalExact / hours : null, trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
