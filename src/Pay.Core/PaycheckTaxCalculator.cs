namespace Pay.Core;

public enum WorkerType
{
    /// <summary>Employee: taxes are withheld from the paycheck.</summary>
    W2,
    /// <summary>Contractor: nothing is withheld; the worker owes self-employment and income tax when filing.</summary>
    Contractor1099
}

/// <summary>
/// The employee's 2020-or-later Form W-4 entries that change federal income tax withholding (Pub 15-T Worksheet 1A).
/// Amounts are as written on the form: Steps 3, 4(a) and 4(b) are yearly, Step 4(c) is per pay period.
/// </summary>
/// <param name="Step2Checked">Step 2(c): the box for two jobs, or married filing jointly with a working spouse.</param>
/// <param name="Step3Credits">Step 3: dependent and other credits for the year.</param>
/// <param name="Step4aOtherIncome">Step 4(a): other income for the year not from jobs.</param>
/// <param name="Step4bDeductions">Step 4(b): deductions for the year, including the 2026 form's qualified tips, overtime,
/// car loan interest and seniors lines.</param>
/// <param name="Step4cExtra">Step 4(c): extra withholding each pay period.</param>
public sealed record W4(
    bool Step2Checked = false,
    double Step3Credits = 0,
    double Step4aOtherIncome = 0,
    double Step4bDeductions = 0,
    double Step4cExtra = 0)
{
    /// <summary>A W-4 with nothing beyond filing status.</summary>
    public static readonly W4 None = new();
}

/// <param name="Pay">Gross pay for one pay period (1099: what the client pays, after business expenses).</param>
/// <param name="W4">Form W-4 entries (W-2 only; a contractor has no W-4). Null means none.</param>
public sealed record PaycheckInput(WorkerType Type, double Pay, PayFrequency Frequency, FilingStatus Status, W4? W4 = null);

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
/// W-2: income tax withholding by Pub 15-T Worksheet 1A for a 2020-or-later Form W-4 (<see cref="W4"/>): the tax for
/// the period is rounded to the dollar, then Step 4(c) is added as entered; Social Security and Medicare from Pub 15,
/// rounded to the cent. 1099: self-employment tax on 92.35% of
/// yearly net (Topic 554) plus an income tax estimate on net minus half the SE tax through the same tables, per period.
/// Estimates only: no state tax, no year-to-date limits, no QBI deduction.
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
            var w4 = input.W4 ?? W4.None;
            var schedules = t.For(w4.Step2Checked);
            // Worksheet 1A lines 1c-1i: the Adjusted Annual Wage Amount.
            var adjusted = Math.Max(0, annual + Units.NonNegative(w4.Step4aOtherIncome)
                - (Units.NonNegative(w4.Step4bDeductions) + schedules.Line1g[input.Status]));
            // Lines 2a-2h, then 3a-3c: the tentative amount per period less the Step 3 credits per period.
            var tentative = t.AnnualTableTax(input.Status, adjusted, w4.Step2Checked) / periods;
            var afterCredits = Math.Max(0, tentative - Units.NonNegative(w4.Step3Credits) / periods);
            // Lines 4a-4b: round the tax for the period (Pub 15-T "Rounding"), then add the extra the employee asked for.
            var incomeTax = RoundHalfUp(afterCredits, 0) + RoundHalfUp(Units.NonNegative(w4.Step4cExtra), 2);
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
        var taxable = Math.Max(0, annual - seAnnual * t.SelfEmploymentDeductibleShare - t.Standard.Line1g[input.Status]);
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
