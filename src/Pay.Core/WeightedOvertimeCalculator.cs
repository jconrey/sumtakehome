namespace Pay.Core;

/// <param name="Rate">Hourly rate for this kind of work.</param>
/// <param name="Hours">Hours worked at that rate in the workweek.</param>
public sealed record PayRateHours(double Rate, double Hours);

/// <param name="Rates">Each rate worked in one workweek and its hours. Rows with no hours add nothing.</param>
/// <param name="OtherPay">The week's other pay that counts toward the regular rate, such as a production bonus.</param>
public sealed record WeightedOvertimeInput(IReadOnlyList<PayRateHours> Rates, double OtherPay = 0);

/// <summary>
/// One workweek's pay at several rates. StraightPay + OvertimePremium = WeeklyPay exactly. RegularRate (the weighted
/// average) and OvertimeRate aren't rounded, and are null with no hours. Trace lists every step.
/// </summary>
public sealed record WeightedOvertimeResult(
    double HoursWorked,
    double OvertimeHours,
    double? RegularRate,
    double? OvertimeRate,
    double StraightPay,
    double OvertimePremium,
    double WeeklyPay,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// Overtime when a workweek mixes pay rates or adds a bonus. The regular rate is all the week's pay over all its hours
/// (29 CFR 778.109 and 778.115, quoted in the year's data as <see cref="TaxTables.RegularRateCite"/>); every hour has
/// already been paid at straight time, so each overtime hour past <see cref="TaxTables.OvertimeWeeklyHours"/> adds
/// (<see cref="TaxTables.OvertimeMultiplier"/> − 1) × the regular rate (29 CFR 778.110(b)). The premium and the week's
/// pay are each rounded to the cent.
/// Mirror: src/Pay.Web/wwwroot/js/calc/weighted-overtime.js. Both are checked against
/// data/test-vectors/weighted-overtime.json.
/// </summary>
public static class WeightedOvertimeCalculator
{
    public static WeightedOvertimeResult Calculate(WeightedOvertimeInput input, TaxTables t)
    {
        double ratePay = 0, hours = 0;
        foreach (var row in input.Rates)
        {
            var h = Units.NonNegative(row.Hours);
            ratePay += Units.NonNegative(row.Rate) * h;
            hours += h;
        }
        var other = Units.NonNegative(input.OtherPay);
        var straightExact = ratePay + other;
        double? regularRate = hours > 0 ? straightExact / hours : null;
        var overtimeHours = Math.Max(0, hours - t.OvertimeWeeklyHours);
        var half = (regularRate ?? 0) * (t.OvertimeMultiplier - 1);
        var premiumExact = half * overtimeHours;
        var weekly = Round(straightExact + premiumExact);
        var premium = Round(premiumExact);
        var straight = Round(weekly - premium);

        List<TraceStep> trace =
        [
            new("weighted.ratePay", ratePay, "cfr-778-115"),
            new("weighted.otherPay", other, "cfr-778-110"),
            new("weighted.straightPay", straight, null),
            new("weighted.hoursWorked", hours, null),
            new("weighted.regularRate", regularRate ?? 0, "cfr-778-115"),
            new("weighted.overtimeHours", overtimeHours, "dol-overtime"),
            new("weighted.halfRate", half, "cfr-778-110"),
            new("weighted.overtimePremium", premium, "cfr-778-110"),
            new("weighted.weeklyPay", weekly, null),
        ];
        return new WeightedOvertimeResult(hours, overtimeHours, regularRate, regularRate * t.OvertimeMultiplier,
            straight, premium, weekly, trace);
    }

    private static double Round(double v) => PaycheckTaxCalculator.RoundHalfUp(v, 2);
}
