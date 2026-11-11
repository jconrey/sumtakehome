using System.Globalization;
using Pay.Core;
using static Pay.Web.Site.NumberText;

namespace Pay.Web.Site;

/// <summary>
/// What the 1099 tax calculator says about a result. Mirror of wwwroot/js/calc/contractor-tax-text.js; both are checked
/// against data/test-vectors/contractor-tax-text.json.
/// </summary>
public static class ContractorTaxText
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    /// <summary>"January 15, 2027".</summary>
    public static string DateText(DateOnly d) => d.ToString("MMMM d, yyyy", En);

    public static string AnswerText(ContractorTaxResult r, int year)
    {
        if (r.Income == 0) return "Enter your 1099 income to see the tax to set aside.";
        if (r.NetProfit == 0) return $"Your expenses are at least your 1099 income, so there's no profit to tax for {year}.";
        if (r.TotalTax == 0)
        {
            return $"There's no federal tax on {Money(r.NetProfit)} of profit for {year}: it's too little for self-employment tax, and under the standard deduction.";
        }
        var parts = $"{Money(r.SelfEmploymentTax)} self-employment tax and {Money(r.IncomeTax)} income tax";
        if (r.AdditionalMedicareTax > 0)
        {
            parts = $"{Money(r.SelfEmploymentTax)} self-employment tax, {Money(r.IncomeTax)} income tax and {Money(r.AdditionalMedicareTax)} Additional Medicare Tax";
        }
        return $"Expect about {Money(r.TotalTax)} in federal tax for {year} ({parts}). Set aside {Format(r.SetAsidePercent!.Value, 1)}% of each 1099 payment.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(ContractorTaxResult r)
    {
        var lines = new List<(string, string)> { ("1099 income", Money(r.Income)) };
        if (r.Expenses > 0) lines.Add(("Business expenses", "−" + Money(r.Expenses)));
        lines.Add(("Net profit", Money(r.NetProfit)));
        lines.Add(("Self-employment tax", Money(r.SelfEmploymentTax)));
        lines.Add(("Federal income tax", Money(r.IncomeTax)));
        if (r.AdditionalMedicareTax > 0) lines.Add(("Additional Medicare Tax", Money(r.AdditionalMedicareTax)));
        lines.Add(("Total federal tax", Money(r.TotalTax)));
        lines.Add(("Each quarterly payment", Money(r.Quarterly)));
        lines.Add(("Left after federal tax", Money(r.LeftAfterTax)));
        return lines;
    }

    /// <summary>The estimated tax payments as (due date, amount); none when they aren't required.</summary>
    public static IReadOnlyList<(string Due, string Amount)> Schedule(ContractorTaxResult r, ContractorTaxData d) =>
        r.EstimatedPaymentsRequired ? d.DueDates.Select(due => (DateText(due), Money(r.Quarterly))).ToList() : [];

    /// <summary>What the estimate assumes and leaves out, for this result.</summary>
    public static IReadOnlyList<string> Notes(ContractorTaxResult r, ContractorTaxData d)
    {
        var t = d.Tables;
        var notes = new List<string>
        {
            "Federal tax on this income only: no W-2 wages or other income, the standard deduction and no credits. State and local income taxes aren't included.",
        };
        if (r.EstimatedPaymentsRequired)
        {
            notes.Add($"To avoid an underpayment penalty, pay at least the smaller of {Money(r.CurrentYearSafeHarbor)} ({Format(d.CurrentYearShare * 100, 0)}% of this year's tax) or {Format(d.PriorYearShare * 100, 0)}% of last year's tax ({Format(d.HigherIncomePriorYearShare * 100, 0)}% if last year's AGI was over {Dollars(d.HigherIncomeAgi[r.Status])}).");
        }
        else if (r.TotalTax > 0)
        {
            notes.Add($"With less than {Dollars(t.EstimatedTaxThreshold)} of tax for the year, you generally don't have to make estimated payments; you can pay it with your return.");
        }
        if (!r.QbiEstimated)
        {
            notes.Add($"Above {Dollars(d.QbiThreshold[r.Status])} of taxable income, the qualified business income deduction depends on your type of business, wages you pay and property (Form 8995-A), so it isn't included. Your tax may be lower.");
        }
        else if (r.QbiDeduction > 0 && r.TaxableBeforeQbi > 0)
        {
            notes.Add($"Includes a {Money(r.QbiDeduction)} qualified business income deduction, which assumes your 1099 work is a business you actively run.");
        }
        if (r.NetEarnings > t.SocialSecurityWageBase && r.OwesSelfEmploymentTax)
        {
            notes.Add($"The Social Security part of self-employment tax stops at {Dollars(t.SocialSecurityWageBase)} of net earnings; this includes that. W-2 wages count toward the same limit.");
        }
        return notes;
    }
}
