using System.Globalization;
using System.Text.Json;

namespace Pay.Core;

public enum FilingStatus
{
    /// <summary>Single or married filing separately (they share a Pub 15-T table).</summary>
    Single,
    MarriedJointly,
    HeadOfHousehold
}

public enum PayFrequency
{
    Weekly,
    Biweekly,
    Semimonthly,
    Monthly
}

/// <summary>One row of a Pub 15-T annual percentage-method table: at least A, withhold C plus D of the amount over A.</summary>
public sealed record TaxRow(double AtLeast, double Tentative, double Rate);

/// <summary>
/// One set of Pub 15-T annual percentage-method tables: the Worksheet 1A line 1g amount and the rate schedules, for a
/// Form W-4 whose Step 2 box is either checked or not.
/// </summary>
public sealed record WithholdingSchedules(
    IReadOnlyDictionary<FilingStatus, double> Line1g,
    IReadOnlyDictionary<FilingStatus, IReadOnlyList<TaxRow>> Schedules);

/// <summary>Which taxes a pre-tax payroll deduction is excluded from (true: the amount isn't wages for that tax).</summary>
public sealed record PretaxExemption(bool IncomeTax, bool SocialSecurityMedicare);

/// <summary>Federal treatment of each pre-tax deduction the calculator takes, from the data's "pretax" section.</summary>
public sealed record PretaxRules(PretaxExemption K401, PretaxExemption Hsa, PretaxExemption Section125);

/// <summary>A sourced fact about a state, for its "how this state taxes your paycheck" section.</summary>
public sealed record StateNote(string Text, string Source);

/// <summary>
/// An employee-paid state payroll program (state insurance withheld from pay): Rate × the program's wages, where its wages
/// are pay less the pre-tax deductions it Excludes ("k401", "hsa", "section125"). WageBase, if any, is the yearly cap.
/// Source backs the rate and base; WagesSource backs which wages count. When the source gives a total premium and the
/// employee's share of it (Washington's Paid Leave), EmployeeShare is that share and the employee pays wages × Rate ×
/// EmployeeShare; otherwise it is 1.
/// </summary>
public sealed record PayrollProgram(
    string Id, string Name, double Rate, double? WageBase, IReadOnlySet<string> Excludes, string Source, string? WagesSource = null,
    double EmployeeShare = 1);

/// <summary>Pay in the state for its pages' examples: medians and employment for all occupations (BLS OEWS).</summary>
public sealed record StateWages(double MedianAnnual, double MedianHourly, double Employment, string Source);

/// <summary>The minimum wage in effect for the year's pay; Effective is the date it took effect, if the source gives it.</summary>
public sealed record StateMinimumWage(double Hourly, string Source, string Cite, DateOnly? Effective);

/// <summary>
/// One state's paycheck rules, from data/tax/&lt;year&gt;/states/&lt;code&gt;.json. Method "none": no state income tax on
/// wages. Cite is the source's own words for the rule. HourlyNote is shown with hourly results (for example, a state's
/// own overtime rule the weekly estimate leaves out).
/// </summary>
public sealed record StateRules(
    string Code, string Name, string Method, string Source, string Cite, IReadOnlyList<StateNote> Notes,
    StateWages? Wages = null, StateMinimumWage? MinimumWage = null, StateNote? HourlyNote = null,
    IReadOnlyList<PayrollProgram>? Programs = null)
{
    public IReadOnlyList<PayrollProgram> Programs { get; init; } = Programs ?? [];
}

/// <summary>A publication the tax data cites, from data/tax/&lt;year&gt;/sources.json.</summary>
public sealed record TaxSource(string Title, string Url, string Publisher, DateOnly Retrieved);

/// <summary>
/// One year's federal paycheck tax figures, read from the data/tax/&lt;year&gt;/ files merged by <see cref="TaxData"/>.
/// Every value there cites its IRS publication; update the files every January.
/// </summary>
public sealed class TaxTables
{
    public const int CurrentYear = 2026;

    public int Year { get; private init; }
    /// <summary>The merged JSON the page inlines for paycheck.js.</summary>
    public string ClientJson { get; private init; } = "";
    public IReadOnlyDictionary<PayFrequency, int> PayPeriods { get; private init; } = null!;
    /// <summary>STANDARD schedules: the Form W-4 Step 2 box is not checked.</summary>
    public WithholdingSchedules Standard { get; private init; } = null!;
    /// <summary>Form W-4, Step 2, Checkbox schedules: the box is checked (line 1g is zero).</summary>
    public WithholdingSchedules Step2Checked { get; private init; } = null!;
    public PretaxRules Pretax { get; private init; } = null!;
    /// <summary>Federal overtime: hours in a workweek after which overtime is due, and its multiple of the regular rate.</summary>
    public double OvertimeWeeklyHours { get; private init; }
    public double OvertimeMultiplier { get; private init; }
    /// <summary>The overtime rule in the source's own words, for pages to quote.</summary>
    public string OvertimeCite { get; private init; } = "";
    /// <summary>How the regular rate is found with several pay rates in a week (29 CFR 778.115), in the source's own words.</summary>
    public string RegularRateCite { get; private init; } = "";
    /// <summary>The Department of Labor's statement that federal law requires no double time, quoted on the double time page.</summary>
    public string DoubleTimeCite { get; private init; } = "";
    /// <summary>How a weekly salary becomes an hourly rate (29 CFR 778.113(a)), in the source's own words.</summary>
    public string SalaryRateCite { get; private init; } = "";
    /// <summary>How a monthly or semimonthly salary becomes a weekly one (29 CFR 778.113(b)), in the source's own words.</summary>
    public string SalaryRatePeriodCite { get; private init; } = "";
    /// <summary>The Department of Labor's statement that federal law requires no paid vacation, quoted on the PTO page.</summary>
    public string PaidLeaveCite { get; private init; } = "";
    /// <summary>Publication 15's rule for withholding on vacation pay, including a payout of unused vacation.</summary>
    public string VacationPayCite { get; private init; } = "";
    /// <summary>State daily overtime rules by state code (data/tax/&lt;year&gt;/state-overtime.json).</summary>
    public IReadOnlyDictionary<string, StateOvertimeRule> StateOvertime { get; private init; } = null!;
    /// <summary>Federal rules for adding up hours worked (data/tax/&lt;year&gt;/time-card.json).</summary>
    public TimeCardRules TimeCard { get; private init; } = null!;

    /// <summary>Holiday rules and presets for the PTO calculator's time-off planner (holidays.json).</summary>
    public HolidayRules Holidays { get; private init; } = null!;
    public double SocialSecurityRate { get; private init; }
    public double SocialSecurityWageBase { get; private init; }
    public double MedicareRate { get; private init; }
    public double AdditionalMedicareRate { get; private init; }
    public double AdditionalMedicareThreshold { get; private init; }
    public double SelfEmploymentFactor { get; private init; }
    public double SelfEmploymentSocialSecurityRate { get; private init; }
    public double SelfEmploymentMedicareRate { get; private init; }
    public double SelfEmploymentDeductibleShare { get; private init; }
    /// <summary>Net earnings from self-employment under this owe no self-employment tax (Schedule SE line 4c).</summary>
    public double SelfEmploymentMinimum { get; private init; }
    /// <summary>Expected tax owed at which estimated payments are generally required.</summary>
    public double EstimatedTaxThreshold { get; private init; }

    /// <summary>States with data for the year, by code ("TX").</summary>
    public IReadOnlyDictionary<string, StateRules> States { get; private init; } = null!;

    /// <summary>Sources by key ("p15t", "p15", "tc554").</summary>
    public IReadOnlyDictionary<string, TaxSource> Sources { get; private init; } = null!;

    public static TaxTables Load(int year = CurrentYear) => Parse(TaxData.Load(year).ToJsonString());

    public static TaxTables Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var w = root.GetProperty("withholding");
        var periods = root.GetProperty("payPeriods");
        var ss = root.GetProperty("socialSecurity");
        var med = root.GetProperty("medicare");
        var se = root.GetProperty("selfEmployment");

        static string Key(FilingStatus s) => s switch
        {
            FilingStatus.MarriedJointly => "married",
            FilingStatus.HeadOfHousehold => "headOfHousehold",
            _ => "single",
        };

        static PretaxExemption Exemption(JsonElement e) =>
            new(e.GetProperty("incomeTax").GetBoolean(), e.GetProperty("socialSecurityMedicare").GetBoolean());

        static WithholdingSchedules Schedules(JsonElement set) => new(
            Enum.GetValues<FilingStatus>().ToDictionary(s => s, s => set.GetProperty("line1g").GetProperty(Key(s)).GetDouble()),
            Enum.GetValues<FilingStatus>().ToDictionary(s => s, s => (IReadOnlyList<TaxRow>)set.GetProperty("schedules").GetProperty(Key(s))
                .EnumerateArray().Select(r => new TaxRow(r[0].GetDouble(), r[1].GetDouble(), r[2].GetDouble())).ToList()));

        return new TaxTables
        {
            Year = root.GetProperty("taxYear").GetInt32(),
            ClientJson = json,
            PayPeriods = new Dictionary<PayFrequency, int>
            {
                [PayFrequency.Weekly] = periods.GetProperty("weekly").GetInt32(),
                [PayFrequency.Biweekly] = periods.GetProperty("biweekly").GetInt32(),
                [PayFrequency.Semimonthly] = periods.GetProperty("semimonthly").GetInt32(),
                [PayFrequency.Monthly] = periods.GetProperty("monthly").GetInt32(),
            },
            Standard = Schedules(w.GetProperty("standard")),
            Step2Checked = Schedules(w.GetProperty("step2Checked")),
            OvertimeWeeklyHours = root.GetProperty("overtime").GetProperty("weeklyHoursThreshold").GetDouble(),
            OvertimeMultiplier = root.GetProperty("overtime").GetProperty("multiplier").GetDouble(),
            OvertimeCite = root.GetProperty("overtime").GetProperty("cite").GetString()!,
            RegularRateCite = root.GetProperty("regularRate").GetProperty("cite").GetString()!,
            DoubleTimeCite = root.GetProperty("doubleTime").GetProperty("cite").GetString()!,
            SalaryRateCite = root.GetProperty("salaryRate").GetProperty("cite").GetString()!,
            SalaryRatePeriodCite = root.GetProperty("salaryRate").GetProperty("periodCite").GetString()!,
            PaidLeaveCite = root.GetProperty("paidLeave").GetProperty("cite").GetString()!,
            VacationPayCite = root.GetProperty("vacationPay").GetProperty("cite").GetString()!,
            StateOvertime = root.GetProperty("stateOvertime").EnumerateObject()
                .Where(p => p.Value.ValueKind == JsonValueKind.Object)
                .ToDictionary(p => p.Name, p => StateOvertimeRule.From(p.Value)),
            TimeCard = TimeCardRules.From(root.GetProperty("timeCard")),
            Holidays = HolidayRules.From(root.GetProperty("holidays")),
            Pretax = new PretaxRules(
                Exemption(root.GetProperty("pretax").GetProperty("k401")),
                Exemption(root.GetProperty("pretax").GetProperty("hsa")),
                Exemption(root.GetProperty("pretax").GetProperty("section125"))),
            SocialSecurityRate = ss.GetProperty("rate").GetDouble(),
            SocialSecurityWageBase = ss.GetProperty("wageBase").GetDouble(),
            MedicareRate = med.GetProperty("rate").GetDouble(),
            AdditionalMedicareRate = med.GetProperty("additionalRate").GetDouble(),
            AdditionalMedicareThreshold = med.GetProperty("additionalThreshold").GetDouble(),
            SelfEmploymentFactor = se.GetProperty("netEarningsFactor").GetDouble(),
            SelfEmploymentSocialSecurityRate = se.GetProperty("socialSecurityRate").GetDouble(),
            SelfEmploymentMedicareRate = se.GetProperty("medicareRate").GetDouble(),
            SelfEmploymentDeductibleShare = se.GetProperty("deductibleShare").GetDouble(),
            SelfEmploymentMinimum = se.GetProperty("minimumNetEarnings").GetProperty("amount").GetDouble(),
            EstimatedTaxThreshold = root.GetProperty("estimatedTax").GetProperty("threshold").GetDouble(),
            States = root.TryGetProperty("states", out var states)
                ? states.EnumerateObject().ToDictionary(p => p.Name, p => new StateRules(
                    p.Value.GetProperty("code").GetString()!,
                    p.Value.GetProperty("name").GetString()!,
                    p.Value.GetProperty("method").GetString()!,
                    p.Value.GetProperty("source").GetString()!,
                    p.Value.GetProperty("cite").GetString()!,
                    p.Value.TryGetProperty("notes", out var notes)
                        ? notes.EnumerateArray().Select(n => new StateNote(n.GetProperty("text").GetString()!, n.GetProperty("source").GetString()!)).ToList()
                        : [],
                    p.Value.TryGetProperty("wages", out var w)
                        ? new StateWages(w.GetProperty("medianAnnual").GetDouble(), w.GetProperty("medianHourly").GetDouble(),
                            w.GetProperty("employment").GetDouble(), w.GetProperty("source").GetString()!)
                        : null,
                    p.Value.TryGetProperty("minimumWage", out var mw)
                        ? new StateMinimumWage(mw.GetProperty("hourly").GetDouble(), mw.GetProperty("source").GetString()!, mw.GetProperty("cite").GetString()!,
                            mw.TryGetProperty("effective", out var eff) ? DateOnly.ParseExact(eff.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null)
                        : null,
                    p.Value.TryGetProperty("hourlyNote", out var hn)
                        ? new StateNote(hn.GetProperty("text").GetString()!, hn.GetProperty("source").GetString()!)
                        : null,
                    p.Value.TryGetProperty("programs", out var programs)
                        ? programs.EnumerateArray().Select(g => new PayrollProgram(
                            g.GetProperty("id").GetString()!,
                            g.GetProperty("name").GetString()!,
                            g.GetProperty("rate").GetDouble(),
                            g.TryGetProperty("wageBase", out var wb) ? wb.GetDouble() : null,
                            g.GetProperty("wages").GetProperty("excludes").EnumerateArray().Select(x => x.GetString()!).ToHashSet(),
                            g.GetProperty("source").GetString()!,
                            g.GetProperty("wages").TryGetProperty("source", out var ws) ? ws.GetString() : null,
                            g.TryGetProperty("employeeShare", out var share) ? share.GetDouble() : 1)).ToList()
                        : []))
                : new Dictionary<string, StateRules>(),
            Sources = root.GetProperty("sources").EnumerateObject()
                .ToDictionary(p => p.Name, p => new TaxSource(
                    p.Value.GetProperty("title").GetString()!,
                    p.Value.GetProperty("url").GetString()!,
                    p.Value.GetProperty("publisher").GetString()!,
                    DateOnly.ParseExact(p.Value.GetProperty("retrieved").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture))),
        };
    }

    public WithholdingSchedules For(bool step2Checked) => step2Checked ? Step2Checked : Standard;

    /// <summary>The annual table row for the amount: the last row whose A ("at least") it reaches.</summary>
    public TaxRow Row(FilingStatus status, double adjustedAnnual, bool step2Checked = false) =>
        For(step2Checked).Schedules[status].Last(r => adjustedAnnual >= r.AtLeast);

    /// <summary>Tentative yearly amount from the annual table: C + D × (amount − A) for the row where amount ≥ A.</summary>
    public double AnnualTableTax(FilingStatus status, double adjustedAnnual, bool step2Checked = false)
    {
        var row = Row(status, adjustedAnnual, step2Checked);
        return row.Tentative + row.Rate * (adjustedAnnual - row.AtLeast);
    }
}
