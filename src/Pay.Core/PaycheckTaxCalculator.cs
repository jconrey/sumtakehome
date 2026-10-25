namespace Pay.Core;

public enum WorkerType
{
    /// <summary>Employee: taxes are withheld from the paycheck.</summary>
    W2,
    /// <summary>Contractor: nothing is withheld; the worker owes self-employment and income tax when filing.</summary>
    Contractor1099
}

/// <param name="Pay">Gross pay for one pay period (1099: what the client pays, after business expenses).</param>
public sealed record PaycheckInput(WorkerType Type, double Pay, PayFrequency Frequency, FilingStatus Status);

/// <summary>
/// Per pay period. W-2 fills IncomeTax, SocialSecurity, Medicare, TotalTax and CentsPerDollar; 1099 fills
/// SelfEmploymentTax, IncomeTaxEstimate, SetAside and SetAsidePercent. TakeHome is pay minus taxes (W-2) or minus the
/// set-aside (1099). The notes flag yearly pay over the Social Security wage base or the Additional Medicare threshold,
/// which per-paycheck math can't follow without year-to-date pay.
/// </summary>
public sealed record PaycheckResult(
    double? IncomeTax,
    double? SocialSecurity,
    double? Medicare,
    double? TotalTax,
    int? CentsPerDollar,
    double? SelfEmploymentTax,
    double? IncomeTaxEstimate,
    double? SetAside,
    double? SetAsidePercent,
    double TakeHome,
    bool OverWageBase,
    bool OverAdditionalMedicare);

/// <summary>
/// Federal taxes on one paycheck, from the year's IRS tables (<see cref="TaxTables"/>).
/// W-2: income tax withholding by Pub 15-T Worksheet 1A for a 2020-or-later Form W-4 with no adjustments, rounded to
/// the dollar; Social Security and Medicare from Pub 15, rounded to the cent. 1099: self-employment tax on 92.35% of
/// yearly net (Topic 554) plus an income tax estimate on net minus half the SE tax through the same tables, per period.
/// Estimates only: no state tax, no W-4 adjustments, no year-to-date limits, no QBI deduction.
/// Mirror: src/Pay.Web/wwwroot/js/calc/paycheck.js. Both are checked against data/test-vectors/federal.json.
/// </summary>
public static class PaycheckTaxCalculator
{
    public static PaycheckResult Calculate(PaycheckInput input, TaxTables t)
    {
        var pay = Units.NonNegative(input.Pay);
        var periods = t.PayPeriods[input.Frequency];
        var annual = pay * periods;
        var overBase = annual > t.SocialSecurityWageBase;
        var overAdditional = annual > t.AdditionalMedicareThreshold;

        if (input.Type == WorkerType.W2)
        {
            var adjusted = Math.Max(0, annual - t.Line1g[input.Status]);
            var incomeTax = RoundHalfUp(t.AnnualTableTax(input.Status, adjusted) / periods, 0);
            var ss = RoundHalfUp(pay * t.SocialSecurityRate, 2);
            var medicare = RoundHalfUp(pay * t.MedicareRate, 2);
            var total = RoundHalfUp(incomeTax + ss + medicare, 2);
            int? cents = pay > 0 ? (int)RoundHalfUp(total / pay * 100, 0) : null;
            return new PaycheckResult(incomeTax, ss, medicare, total, cents, null, null, null, null,
                RoundHalfUp(pay - total, 2), overBase, overAdditional);
        }

        var seBase = annual * t.SelfEmploymentFactor;
        var seAnnual = Math.Min(seBase, t.SocialSecurityWageBase) * t.SelfEmploymentSocialSecurityRate
            + seBase * t.SelfEmploymentMedicareRate;
        var taxable = Math.Max(0, annual - seAnnual * t.SelfEmploymentDeductibleShare - t.Line1g[input.Status]);
        var se = RoundHalfUp(seAnnual / periods, 2);
        var income = RoundHalfUp(t.AnnualTableTax(input.Status, taxable) / periods, 2);
        var aside = RoundHalfUp(se + income, 2);
        double? percent = pay > 0 ? aside / pay * 100 : null;
        return new PaycheckResult(null, null, null, null, null, se, income, aside, percent,
            RoundHalfUp(pay - aside, 2), overBase, overAdditional);
    }

    /// <summary>Halves round up (Pub 15-T: 50 cents and over to the next dollar). The tiny nudge absorbs binary noise
    /// such as 43.399999... for 700 × 6.2%, so the result matches the amount worked by hand.</summary>
    public static double RoundHalfUp(double v, int places)
    {
        var factor = Math.Pow(10, places);
        return Math.Sign(v) * Math.Floor(Math.Abs(v) * factor * (1 + 1e-12) + 0.5) / factor;
    }
}
