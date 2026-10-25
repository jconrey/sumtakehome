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
    public IReadOnlyDictionary<FilingStatus, double> Line1g { get; private init; } = null!;
    public IReadOnlyDictionary<FilingStatus, IReadOnlyList<TaxRow>> Schedules { get; private init; } = null!;
    public double SocialSecurityRate { get; private init; }
    public double SocialSecurityWageBase { get; private init; }
    public double MedicareRate { get; private init; }
    public double AdditionalMedicareRate { get; private init; }
    public double AdditionalMedicareThreshold { get; private init; }
    public double SelfEmploymentFactor { get; private init; }
    public double SelfEmploymentSocialSecurityRate { get; private init; }
    public double SelfEmploymentMedicareRate { get; private init; }
    public double SelfEmploymentDeductibleShare { get; private init; }
    /// <summary>Expected tax owed at which estimated payments are generally required.</summary>
    public double EstimatedTaxThreshold { get; private init; }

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
            Line1g = Enum.GetValues<FilingStatus>().ToDictionary(s => s, s => w.GetProperty("line1g").GetProperty(Key(s)).GetDouble()),
            Schedules = Enum.GetValues<FilingStatus>().ToDictionary(s => s, s => (IReadOnlyList<TaxRow>)w.GetProperty("schedules").GetProperty(Key(s))
                .EnumerateArray().Select(r => new TaxRow(r[0].GetDouble(), r[1].GetDouble(), r[2].GetDouble())).ToList()),
            SocialSecurityRate = ss.GetProperty("rate").GetDouble(),
            SocialSecurityWageBase = ss.GetProperty("wageBase").GetDouble(),
            MedicareRate = med.GetProperty("rate").GetDouble(),
            AdditionalMedicareRate = med.GetProperty("additionalRate").GetDouble(),
            AdditionalMedicareThreshold = med.GetProperty("additionalThreshold").GetDouble(),
            SelfEmploymentFactor = se.GetProperty("netEarningsFactor").GetDouble(),
            SelfEmploymentSocialSecurityRate = se.GetProperty("socialSecurityRate").GetDouble(),
            SelfEmploymentMedicareRate = se.GetProperty("medicareRate").GetDouble(),
            SelfEmploymentDeductibleShare = se.GetProperty("deductibleShare").GetDouble(),
            EstimatedTaxThreshold = root.GetProperty("estimatedTax").GetProperty("threshold").GetDouble(),
            Sources = root.GetProperty("sources").EnumerateObject()
                .ToDictionary(p => p.Name, p => new TaxSource(
                    p.Value.GetProperty("title").GetString()!,
                    p.Value.GetProperty("url").GetString()!,
                    p.Value.GetProperty("publisher").GetString()!,
                    DateOnly.ParseExact(p.Value.GetProperty("retrieved").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture))),
        };
    }

    /// <summary>Tentative yearly amount from the annual table: C + D × (amount − A) for the row where amount ≥ A.</summary>
    public double AnnualTableTax(FilingStatus status, double adjustedAnnual)
    {
        var row = Schedules[status].Last(r => adjustedAnnual >= r.AtLeast);
        return row.Tentative + row.Rate * (adjustedAnnual - row.AtLeast);
    }
}
