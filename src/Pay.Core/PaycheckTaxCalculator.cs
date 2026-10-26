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

/// <summary>Pre-tax payroll deductions taken from each paycheck. Which taxes each one lowers is data (<see cref="PretaxRules"/>).</summary>
/// <param name="K401">Traditional 401(k) elective deferral.</param>
/// <param name="Hsa">HSA contribution through a section 125 cafeteria plan.</param>
/// <param name="Section125">Health, dental and vision premiums paid through a section 125 cafeteria plan.</param>
public sealed record PretaxDeductions(double K401 = 0, double Hsa = 0, double Section125 = 0)
{
    public static readonly PretaxDeductions None = new();
}

/// <summary>Hourly pay: the rate and the hours worked in a typical week.</summary>
public sealed record HourlyPay(double Rate, double HoursPerWeek);

/// <param name="Pay">Gross pay for one pay period (1099: what the client pays, after business expenses). Ignored when
/// <paramref name="Hourly"/> is given.</param>
/// <param name="W4">Form W-4 entries (W-2 only; a contractor has no W-4). Null means none.</param>
/// <param name="Pretax">Pre-tax payroll deductions per paycheck (W-2 only). Null means none.</param>
/// <param name="Hourly">Hourly rate and hours per week, in place of <paramref name="Pay"/>. Null means salaried.</param>
/// <param name="AnnualPay">Pay for the year, in place of <paramref name="Pay"/> (when not hourly): divided by the pay
/// periods and rounded to the cent.</param>
/// <param name="State">State code ("TX") to add that state's income tax; null for federal only.</param>
public sealed record PaycheckInput(
    WorkerType Type, double Pay, PayFrequency Frequency, FilingStatus Status, W4? W4 = null, PretaxDeductions? Pretax = null,
    HourlyPay? Hourly = null, double? AnnualPay = null, string? State = null);

/// <summary>
/// One state payroll program's amount for the paycheck, and whether the year's wages pass its wage base. Rate is what the
/// employee pays (the program's rate × the employee's share).
/// </summary>
public sealed record ProgramResult(string Id, string Name, double Rate, double Amount, double? WageBase, bool OverWageBase);

/// <summary>
/// One step of the math, for "Show the math": a stable id (the page looks up its label and formula in
/// Pay.Web's TraceLabels.json), the amount (unrounded unless the step itself rounds) and the key of the source it
/// comes from in the year's sources.json (null for plain arithmetic).
/// </summary>
public sealed record TraceStep(string Id, double Amount, string? Source);

/// <summary>
/// Per pay period. GrossPay is the pay entered, or the hourly pay worked out; OvertimePay is its overtime part (hourly
/// employees only). StateIncomeTax is filled when a state is given (both worker types) and is part of TotalTax or
/// SetAside. W-2 fills IncomeTax, SocialSecurity, Medicare, TotalTax, CentsPerDollar and PretaxDeductions (the
/// deductions taken, capped at the pay); 1099 fills SelfEmploymentTax, IncomeTaxEstimate, SetAside and SetAsidePercent.
/// TakeHome is pay minus deductions and taxes (W-2) or minus the set-aside (1099). The notes flag yearly Social Security
/// and Medicare wages over the wage base or the Additional Medicare threshold, which per-paycheck math can't follow
/// without year-to-date pay. Programs are the state's employee-paid payroll programs (W-2 with a state), taken out of
/// take-home but not part of TotalTax; ProgramsTotal is their sum (W-2 only). Trace lists every step in order.
/// </summary>
public sealed record PaycheckResult(
    double GrossPay,
    double? OvertimePay,
    double? IncomeTax,
    double? SocialSecurity,
    double? Medicare,
    double? TotalTax,
    int? CentsPerDollar,
    double? PretaxDeductions,
    double? StateIncomeTax,
    double? SelfEmploymentTax,
    double? IncomeTaxEstimate,
    double? SetAside,
    double? SetAsidePercent,
    double TakeHome,
    bool OverWageBase,
    bool OverAdditionalMedicare,
    IReadOnlyList<TraceStep> Trace,
    IReadOnlyList<ProgramResult> Programs,
    double? ProgramsTotal);

/// <summary>
/// Federal taxes on one paycheck, from the year's IRS tables (<see cref="TaxTables"/>). Hourly pay is figured per
/// workweek, with overtime past the federal threshold for employees, then spread over the year's pay periods.
/// W-2: income tax withholding by Pub 15-T Worksheet 1A for a 2020-or-later Form W-4 (<see cref="W4"/>): the tax for
/// the period is rounded to the dollar, then Step 4(c) is added as entered; Social Security and Medicare from Pub 15,
/// rounded to the cent, on wages less the pre-tax deductions each tax excludes (<see cref="PretaxRules"/>). 1099: self-employment tax on 92.35% of
/// yearly net (Topic 554) plus an income tax estimate on net minus half the SE tax through the same tables, per period.
/// Estimates only: no state tax, no year-to-date limits, no QBI deduction.
/// Mirror: src/Pay.Web/wwwroot/js/calc/paycheck.js. Both are checked against data/test-vectors/federal.json.
/// </summary>
public static class PaycheckTaxCalculator
{
    public static PaycheckResult Calculate(PaycheckInput input, TaxTables t)
    {
        var periods = t.PayPeriods[input.Frequency];
        var (pay, overtimePay) = GrossPay(input, periods, t);
        var annual = pay * periods;
        var overBase = annual > t.SocialSecurityWageBase;
        var overAdditional = annual > t.AdditionalMedicareThreshold;
        var trace = new List<TraceStep> { new("gross.pay", pay, null) };
        var state = StateTax(input, t);
        if (overtimePay is { } ot)
        {
            trace.Add(new("gross.overtime", ot, "dol-overtime"));
        }

        if (input.Type == WorkerType.W2)
        {
            var d = input.Pretax ?? PretaxDeductions.None;
            var rules = t.Pretax;
            (double Amount, PretaxExemption Exempt)[] entered =
            [
                (Units.NonNegative(d.K401), rules.K401),
                (Units.NonNegative(d.Hsa), rules.Hsa),
                (Units.NonNegative(d.Section125), rules.Section125),
            ];
            var deducted = Math.Min(pay, entered.Sum(e => e.Amount));
            var incomeWages = pay - Math.Min(pay, entered.Where(e => e.Exempt.IncomeTax).Sum(e => e.Amount));
            var ficaWages = pay - Math.Min(pay, entered.Where(e => e.Exempt.SocialSecurityMedicare).Sum(e => e.Amount));
            overBase = ficaWages * periods > t.SocialSecurityWageBase;
            overAdditional = ficaWages * periods > t.AdditionalMedicareThreshold;
            annual = incomeWages * periods; // Worksheet 1A lines 1a-1c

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
            var ss = RoundHalfUp(ficaWages * t.SocialSecurityRate, 2);
            var medicare = RoundHalfUp(ficaWages * t.MedicareRate, 2);
            var total = RoundHalfUp(incomeTax + ss + medicare + (state?.Amount ?? 0), 2);
            int? cents = pay > 0 ? (int)RoundHalfUp(total / pay * 100, 0) : null;
            // State payroll programs: each on pay less the deductions it excludes.
            var keyed = new (string Key, double Amount)[] { ("k401", entered[0].Amount), ("hsa", entered[1].Amount), ("section125", entered[2].Amount) };
            var programs = new List<ProgramResult>();
            var programSteps = new List<TraceStep>();
            foreach (var g in input.State is { } sc ? t.States[sc].Programs : [])
            {
                var wages = pay - Math.Min(pay, keyed.Where(k => g.Excludes.Contains(k.Key)).Sum(k => k.Amount));
                var amount = RoundHalfUp(wages * g.Rate * g.EmployeeShare, 2);
                programs.Add(new ProgramResult(g.Id, g.Name, g.Rate * g.EmployeeShare, amount, g.WageBase, g.WageBase is { } cap && wages * periods > cap));
                programSteps.Add(new($"program.{g.Id}.wages", wages, g.Source));
                programSteps.Add(new($"program.{g.Id}.amount", amount, g.Source));
            }
            var programsTotal = RoundHalfUp(programs.Sum(g => g.Amount), 2);
            var takeHome = RoundHalfUp(pay - deducted - total - programsTotal, 2);
            trace.AddRange(
            [
                new("pretax.deductions", deducted, null),
                new("federal.wages", incomeWages, "p15t"),
                new("federal.annualWages", annual, "p15t"),
                new("federal.step4a", Units.NonNegative(w4.Step4aOtherIncome), "p15t"),
                new("federal.step4b", Units.NonNegative(w4.Step4bDeductions), "p15t"),
                new("federal.line1g", schedules.Line1g[input.Status], "p15t"),
                new("federal.adjustedAnnual", adjusted, "p15t"),
                .. TableSteps("federal", t.Row(input.Status, adjusted, w4.Step2Checked), adjusted),
                new("federal.tentative", tentative, "p15t"),
                new("federal.step3PerPeriod", Units.NonNegative(w4.Step3Credits) / periods, "p15t"),
                new("federal.afterCredits", afterCredits, "p15t"),
                new("federal.rounded", RoundHalfUp(afterCredits, 0), "p15t"),
                new("federal.step4c", RoundHalfUp(Units.NonNegative(w4.Step4cExtra), 2), "p15t"),
                new("federal.withholding", incomeTax, "p15t"),
                new("fica.wages", ficaWages, "p15"),
                new("fica.socialSecurity", ss, "p15"),
                new("fica.medicare", medicare, "p15"),
                .. state is { } st ? [st] : Array.Empty<TraceStep>(),
                .. programSteps,
                new("total.taxes", total, null),
                new("total.takeHome", takeHome, null),
            ]);
            return new PaycheckResult(pay, overtimePay, incomeTax, ss, medicare, total, cents, RoundHalfUp(deducted, 2), state?.Amount, null, null, null, null,
                takeHome, overBase, overAdditional, trace, programs, programsTotal);
        }

        var seBase = annual * t.SelfEmploymentFactor;
        var seAnnual = Math.Min(seBase, t.SocialSecurityWageBase) * t.SelfEmploymentSocialSecurityRate
            + seBase * t.SelfEmploymentMedicareRate;
        var taxable = Math.Max(0, annual - seAnnual * t.SelfEmploymentDeductibleShare - t.Standard.Line1g[input.Status]);
        var se = RoundHalfUp(seAnnual / periods, 2);
        var income = RoundHalfUp(t.AnnualTableTax(input.Status, taxable) / periods, 2);
        var aside = RoundHalfUp(se + income + (state?.Amount ?? 0), 2);
        double? percent = pay > 0 ? aside / pay * 100 : null;
        var contractorTakeHome = RoundHalfUp(pay - aside, 2);
        trace.AddRange(
        [
            new("se.annualNet", annual, "tc554"),
            new("se.base", seBase, "tc554"),
            new("se.socialSecurity", Math.Min(seBase, t.SocialSecurityWageBase) * t.SelfEmploymentSocialSecurityRate, "tc554"),
            new("se.medicare", seBase * t.SelfEmploymentMedicareRate, "tc554"),
            new("se.annual", seAnnual, "tc554"),
            new("se.perPeriod", se, "tc554"),
            new("income.deductibleHalf", seAnnual * t.SelfEmploymentDeductibleShare, "tc554"),
            new("income.line1g", t.Standard.Line1g[input.Status], "p15t"),
            new("income.adjustedAnnual", taxable, "p15t"),
            .. TableSteps("income", t.Row(input.Status, taxable), taxable),
            new("income.perPeriod", income, "p15t"),
            .. state is { } st1099 ? [st1099] : Array.Empty<TraceStep>(),
            new("total.setAside", aside, null),
            new("total.takeHome", contractorTakeHome, null),
        ]);
        return new PaycheckResult(pay, overtimePay, null, null, null, null, null, null, state?.Amount, se, income, aside, percent,
            contractorTakeHome, overBase, overAdditional, trace, [], null);
    }

    /// <summary>
    /// The state's income tax for the period, as a trace step citing the state's source; null with no state. Method
    /// "none" is zero. Other methods arrive with the states that use them.
    /// </summary>
    private static TraceStep? StateTax(PaycheckInput input, TaxTables t)
    {
        if (input.State is not { } code) return null;
        if (!t.States.TryGetValue(code, out var rules)) throw new ArgumentException($"No {t.Year} tax data for state {code}.", nameof(input));
        return rules.Method switch
        {
            "none" => new TraceStep("state.incomeTax", 0, rules.Source),
            _ => throw new NotSupportedException($"State method {rules.Method} ({code}) isn't built yet."),
        };
    }

    /// <summary>Worksheet 1A lines 2b-2g as trace steps: the row's A, C and D, and C + D × (amount − A).</summary>
    private static TraceStep[] TableSteps(string prefix, TaxRow row, double adjusted) =>
    [
        new($"{prefix}.bracketStart", row.AtLeast, "p15t"),
        new($"{prefix}.bracketBase", row.Tentative, "p15t"),
        new($"{prefix}.bracketRate", row.Rate, "p15t"),
        new($"{prefix}.annualTentative", row.Tentative + row.Rate * (adjusted - row.AtLeast), "p15t"),
    ];

    /// <summary>
    /// Pay for the period, and its overtime part (null unless an hourly employee). Hourly: the week's pay, with hours past
    /// the overtime threshold at the overtime multiple for an employee, times the weeks in a year over the pay periods,
    /// rounded to the cent.
    /// </summary>
    private static (double Pay, double? Overtime) GrossPay(PaycheckInput input, int periods, TaxTables t)
    {
        if (input.Hourly is not { } h)
        {
            return input.AnnualPay is { } yearly
                ? (RoundHalfUp(Units.NonNegative(yearly) / periods, 2), null)
                : (Units.NonNegative(input.Pay), null);
        }
        var rate = Units.NonNegative(h.Rate);
        var hours = Units.NonNegative(h.HoursPerWeek);
        var weeks = t.PayPeriods[PayFrequency.Weekly];
        if (input.Type != WorkerType.W2)
        {
            return (RoundHalfUp(rate * hours * weeks / periods, 2), null);
        }
        var overtimeHours = Math.Max(0, hours - t.OvertimeWeeklyHours);
        var overtimeWeekly = rate * t.OvertimeMultiplier * overtimeHours;
        var weekly = rate * (hours - overtimeHours) + overtimeWeekly;
        return (RoundHalfUp(weekly * weeks / periods, 2), RoundHalfUp(overtimeWeekly * weeks / periods, 2));
    }

    /// <summary>Halves round up (Pub 15-T: 50 cents and over to the next dollar). The tiny nudge absorbs binary noise
    /// such as 43.399999... for 700 × 6.2%, so the result matches the amount worked by hand.</summary>
    public static double RoundHalfUp(double v, int places)
    {
        var factor = Math.Pow(10, places);
        return Math.Sign(v) * Math.Floor(Math.Abs(v) * factor * (1 + 1e-12) + 0.5) / factor;
    }
}
