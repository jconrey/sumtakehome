using Pay.Core;
using static Pay.Web.Site.NumberText;

namespace Pay.Web.Site;

/// <summary>
/// What a paycheck page says about a result: the big number, the answer as a sentence, the line items, the notes on
/// what the estimate leaves out, and the rows of "Show the math". The server renders these; paycheck-text.js mirrors
/// them so live results read the same. Both are checked against data/test-vectors/paycheck-text.json. A state page passes
/// its state's rules; the national page passes none (federal only).
/// </summary>
public static class PaycheckText
{
    public static string PeriodText(PayFrequency f) => f switch
    {
        PayFrequency.Biweekly => "every two weeks",
        PayFrequency.Semimonthly => "twice a month",
        PayFrequency.Monthly => "a month",
        _ => "a week",
    };

    public static string PrimaryLabel(WorkerType type) =>
        type == WorkerType.Contractor1099 ? "Set aside for taxes" : "Take-home pay";

    public static string PrimaryText(WorkerType type, PaycheckResult r) =>
        Money(type == WorkerType.Contractor1099 ? r.SetAside!.Value : r.TakeHome);

    /// <summary>"Texas has no state income tax." for a state that doesn't tax wages; empty otherwise.</summary>
    private static string StateSentence(StateRules? state) =>
        state is { Method: "none" } ? $" {state.Name} has no state income tax." : "";

    public static string AnswerText(WorkerType type, PayFrequency f, PaycheckResult r, StateRules? state = null)
    {
        if (r.GrossPay == 0) return "Enter your pay to see your take-home pay.";
        var period = PeriodText(f);
        var taxes = state is null ? "federal taxes" : "taxes";
        if (type == WorkerType.Contractor1099)
        {
            return $"Nothing is withheld from 1099 pay, so from {Money(r.GrossPay)} {period} set aside about "
                + $"{Money(r.SetAside!.Value)} for {taxes}. That leaves {Money(r.TakeHome)}.{StateSentence(state)}";
        }
        // Where the rest goes besides taxes: "and $X to pre-tax deductions", or ", $X to … and $Y to …".
        var also = new List<string>();
        if (r.PretaxDeductions is > 0) also.Add($"{Money(r.PretaxDeductions.Value)} to pre-tax deductions");
        also.AddRange(r.Programs.Where(g => g.Amount > 0).Select(g => $"{Money(g.Amount)} to {g.Name}"));
        var rest = also.Count switch
        {
            0 => "",
            1 => $" and {also[0]}",
            _ => ", " + string.Join(", ", also.Take(also.Count - 1)) + $" and {also[^1]}",
        };
        return $"From {Money(r.GrossPay)} {period}, about {Money(r.TotalTax!.Value)} goes to {taxes}{rest}. "
            + $"You take home {Money(r.TakeHome)}.{StateSentence(state)}";
    }

    /// <summary>"Federal taxes take 16¢ of each dollar." or "That's 19.3% of your pay."; empty with no pay.</summary>
    public static string ShareOfPayText(WorkerType type, PaycheckResult r, StateRules? state = null)
    {
        if (r.GrossPay == 0) return "";
        return type == WorkerType.Contractor1099
            ? $"That's {Format(r.SetAsidePercent!.Value, 1)}% of your pay."
            : $"{(state is null ? "Federal taxes" : "Taxes")} take {r.CentsPerDollar}¢ of each dollar.";
    }

    public static IReadOnlyList<(string Label, string Value)> Lines(WorkerType type, PaycheckResult r, TaxTables t, StateRules? state = null)
    {
        (string, string)? stateLine = state is null ? null : ($"{state.Name} income tax", Money(r.StateIncomeTax ?? 0));
        var lines = new List<(string, string)> { ("Gross pay", Money(r.GrossPay)) };
        if (r.OvertimePay is > 0) lines.Add(("Overtime, included above", Money(r.OvertimePay.Value)));
        if (type == WorkerType.Contractor1099)
        {
            lines.Add(("Self-employment tax", Money(r.SelfEmploymentTax!.Value)));
            lines.Add(("Income tax (estimate)", Money(r.IncomeTaxEstimate!.Value)));
            if (stateLine is { } s1099) lines.Add(s1099);
            lines.Add(("Set aside", Money(r.SetAside!.Value)));
            lines.Add(("Left after setting aside", Money(r.TakeHome)));
            return lines;
        }
        lines.Add(("Federal income tax", Money(r.IncomeTax!.Value)));
        lines.Add(($"Social Security ({Percent(t.SocialSecurityRate)})", Money(r.SocialSecurity!.Value)));
        lines.Add(($"Medicare ({Percent(t.MedicareRate)})", Money(r.Medicare!.Value)));
        if (stateLine is { } s) lines.Add(s);
        foreach (var g in r.Programs) lines.Add(($"{g.Name} ({Percent(g.Rate)})", Money(g.Amount)));
        if (r.PretaxDeductions is > 0) lines.Add(("Pre-tax deductions", Money(r.PretaxDeductions.Value)));
        lines.Add(("Take-home pay", Money(r.TakeHome)));
        return lines;
    }

    /// <summary>What the estimate leaves out, for this result.</summary>
    public static IReadOnlyList<string> Notes(WorkerType type, PayFrequency f, bool hourly, PaycheckResult r, TaxTables t, StateRules? state = null)
    {
        var notes = new List<string>
        {
            state is null ? "Federal taxes only: state and local income taxes aren't included." : "Local taxes, if any, aren't included.",
        };
        if (type == WorkerType.Contractor1099)
        {
            if (r.OverWageBase) notes.Add($"The Social Security part of self-employment tax stops at {Dollars(t.SocialSecurityWageBase)} of earnings for the year; this estimate includes that.");
            if (r.OverAdditionalMedicare) notes.Add($"Above {Dollars(t.AdditionalMedicareThreshold)} for the year there's also {Percent(t.AdditionalMedicareRate)} Additional Medicare tax, which isn't included.");
            notes.Add("The qualified business income deduction, which can lower income tax, isn't included.");
            return notes;
        }
        if (r.OverWageBase) notes.Add($"Social Security stops once your pay for the year passes {Dollars(t.SocialSecurityWageBase)}; this estimate doesn't track pay so far this year.");
        if (r.OverAdditionalMedicare) notes.Add($"Above {Dollars(t.AdditionalMedicareThreshold)} for the year, employers also withhold {Percent(t.AdditionalMedicareRate)} Additional Medicare tax, which isn't included.");
        foreach (var g in r.Programs.Where(g => g.OverWageBase))
        {
            notes.Add($"{g.Name} stops once your wages for the year pass {Dollars(g.WageBase!.Value)}; this estimate doesn't track pay so far this year.");
        }
        if (hourly && f is PayFrequency.Semimonthly or PayFrequency.Monthly) notes.Add("Hourly pay on a twice-a-month or monthly schedule is an average paycheck, since those periods don't hold whole weeks.");
        if (hourly && state?.HourlyNote is { } stateNote) notes.Add(stateNote.Text);
        return notes;
    }

    /// <summary>"Show the math": each trace step's label, formula and amount, in order.</summary>
    public static IReadOnlyList<(string Label, string Formula, string Value)> MathRows(PaycheckResult r, TraceLabels labels) =>
        MathRows(r.Trace, labels);

    /// <summary>"Show the math" rows for any engine's trace (the overtime calculator's too).</summary>
    public static IReadOnlyList<(string Label, string Formula, string Value)> MathRows(IEnumerable<TraceStep> trace, TraceLabels labels) =>
        trace.Select(s =>
        {
            var l = labels.Steps[s.Id];
            return (l.Label, l.Formula, StepValue(l.Format, s.Amount));
        }).ToList();

    /// <summary>A trace amount in its label's format: "6.2%", "45 hours" or "$1,234.56".</summary>
    public static string StepValue(string format, double amount) => format switch
    {
        "percent" => Percent(amount),
        "hours" => Format(amount, 2) + (amount == 1 ? " hour" : " hours"),
        _ => Money(amount),
    };
}
