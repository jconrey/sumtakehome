using Pay.Core;
using static Pay.Web.Site.NumberText;

namespace Pay.Web.Site;

/// <summary>
/// What the no-tax-on-overtime page says about a result. Mirror of wwwroot/js/calc/overtime-deduction-text.js; both are
/// checked against data/test-vectors/overtime-deduction-text.json.
/// </summary>
public static class OvertimeDeductionText
{
    public static string AnswerText(OvertimeDeductionResult r)
    {
        if (!r.Eligible) return "Married couples filing separately can't take the overtime deduction: you have to file a joint return.";
        if (r.Qualified == 0) return "Enter your overtime to see your deduction.";
        if (r.Deduction == 0) return $"Your income is over the limit, so there's no overtime deduction on your {r.Year} return.";
        return r.TaxSaved > 0
            ? $"You can deduct {Money(r.Deduction)} of overtime on your {r.Year} return, which saves about {Money(r.TaxSaved)} in federal income tax ({Percent(r.MarginalRate)} bracket)."
            : $"You can deduct {Money(r.Deduction)} of overtime on your {r.Year} return, but your income is under the standard deduction, so there's no federal income tax for it to save.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(OvertimeDeductionResult r, AnnualTax y)
    {
        var lines = new List<(string, string)> { ("Qualified overtime (the extra half)", Money(r.Qualified)) };
        if (r.Eligible)
        {
            lines.Add(($"Up to the {Dollars(r.Cap)} cap", Money(r.Limited)));
            if (r.Reduction > 0)
            {
                lines.Add(($"Less for income over {Dollars(y.OvertimePhaseOutStart[r.Status])}", "−" + Money(r.Reduction)));
            }
        }
        lines.Add(("Overtime deduction", Money(r.Deduction)));
        lines.Add(("Federal income tax saved", Money(r.TaxSaved)));
        return lines;
    }

    public static IReadOnlyList<string> Notes(OvertimeDeductionResult r)
    {
        var notes = new List<string>();
        if (r.Deduction > 0)
        {
            notes.Add("Social Security and Medicare still come out of your overtime. The deduction lowers federal income tax only.");
            notes.Add(r.Year >= 2026
                ? "To get it in your paychecks instead of at tax time, include it in the Deductions Worksheet for Step 4(b) of a new Form W-4."
                : $"Claim it on Schedule 1-A with your {r.Year} return.");
        }
        return notes;
    }
}
