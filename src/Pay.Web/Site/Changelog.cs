namespace Pay.Web.Site;

/// <summary>One dated change readers would care about: a new page, new tax figures, a correction.</summary>
public sealed record ChangelogEntry(DateOnly Date, string Text);

/// <summary>
/// What changed on the site, newest first, for /changelog. Add an entry in the same pull request as any change to tax
/// figures, a new page, or a fix to a number (the annual update runbook in docs/architecture.md ends here).
/// </summary>
public static class Changelog
{
    public static readonly IReadOnlyList<ChangelogEntry> Entries =
    [
        new(new DateOnly(2026, 11, 12), "Added a time-off planner to the PTO calculator: pick your holidays (the 11 federal holidays of 5 U.S.C. 6103, common employer days off or your own), and it finds the PTO days that make the longest breaks for the fewest PTO days over the next 12 months, as your balance, cap and carryover limit allow, on a calendar. Federal holiday dates are checked against OPM's published 2026 and 2027 schedules."),
        new(new DateOnly(2026, 11, 11), "Added the salary to hourly calculator: a yearly, monthly, twice-monthly, biweekly or weekly salary as an hourly rate, or an hourly rate as a salary, by the method of 29 CFR 778.113, checked against the regulation's worked examples."),
        new(new DateOnly(2026, 11, 11), "Added the time card calculator: hours worked from clock-in and clock-out times less unpaid breaks, for one or two workweeks, in hours and minutes and decimal hours, with optional clock rounding (29 CFR 785.48(b)) and pay with federal overtime figured week by week (29 CFR 778.104)."),
        new(new DateOnly(2026, 11, 11), "Added the 1099 tax calculator: 2026 self-employment tax (Schedule SE), federal income tax with the standard and qualified business income deductions, Additional Medicare Tax, and quarterly estimated payments and due dates from Form 1040-ES. The paycheck calculator's 1099 mode now follows Schedule SE's rule that net earnings under $400 owe no self-employment tax."),
        new(new DateOnly(2026, 11, 11), "Added the PTO calculator: paid time off earned per paycheck and per year from a yearly allowance or hours worked, with paychecks a year from IRS Publication 15-T, a balance projection with a cap, hours and days, and what the balance is worth; it quotes the Department of Labor on why federal law requires no paid vacation."),
        new(new DateOnly(2026, 11, 8), "Added the double time calculator: the double-time rate and pay for regular, time-and-a-half and double-time hours, with the Department of Labor's statement that federal law doesn't require double time and California's rule that does."),
        new(new DateOnly(2026, 11, 8), "Added overtime calculators for Alaska, Nevada and Colorado: daily and weekly overtime from each state's statute, regulation or order, including Nevada's $18.00-an-hour line for daily overtime, checked against the Nevada Labor Commissioner's worked examples."),
        new(new DateOnly(2026, 11, 8), "Added the California overtime calculator: daily overtime after 8 hours, double time after 12, the seventh-day rule and weekly overtime on regular hours, from the Labor Commissioner's Office, checked against its worked examples."),
        new(new DateOnly(2026, 11, 8), "Added the weighted overtime calculator: overtime on the regular rate when a workweek mixes pay rates or adds a bonus (29 CFR 778.109, 778.110 and 778.115), checked against the regulation's and the Department of Labor's worked examples."),
        new(new DateOnly(2026, 11, 8), "The overtime calculator now quotes the Department of Labor's overtime rule word for word."),
        new(new DateOnly(2026, 11, 6), "Added the no tax on overtime calculator: the qualified overtime deduction for 2025 and 2026 returns (26 U.S.C. 225 and Schedule 1-A), with the federal income tax it saves from the IRS's 2025 and 2026 tax rate tables and standard deductions."),
        new(new DateOnly(2026, 11, 6), "Added the overtime calculator: one week's pay at time and a half or double time, with overtime after 40 hours in a workweek (U.S. Department of Labor), per paycheck and per year."),
        new(new DateOnly(2026, 10, 26), "Added the Washington paycheck calculator: no state income tax, with the employee's Paid Family and Medical Leave and WA Cares premiums from the Employment Security Department."),
        new(new DateOnly(2026, 10, 26), "Added the Alaska paycheck calculator: no state income tax, with the employee's unemployment insurance contribution from the Alaska Department of Labor."),
        new(new DateOnly(2026, 10, 26), "Added paycheck calculators for Florida, Nevada, New Hampshire, South Dakota, Tennessee, Texas and Wyoming, each citing the state's own source, with its median pay (BLS, May 2025) and its 2026 minimum wage."),
        new(new DateOnly(2026, 10, 25), "Launched the paycheck calculator with 2026 federal figures: income tax withholding by IRS Publication 15-T with every W-4 step, Social Security and Medicare, 401(k), HSA and health-premium deductions, hourly pay with federal overtime, 1099 set-asides, and the math for every step."),
    ];
}
