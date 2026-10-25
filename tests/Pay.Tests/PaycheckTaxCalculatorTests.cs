using System.Globalization;
using Pay.Core;

namespace Pay.Tests;

public class PaycheckTaxCalculatorTests
{
    private const string VectorName = "federal";
    private static readonly TaxTables Tables = TaxTables.Load();

    public sealed record VectorInput(string Type, string Pay, string Frequency, string Status);

    public sealed record VectorExpected(
        double? IncomeTax, double? SocialSecurity, double? Medicare, double? TotalTax, double? TakeHome, int? CentsPerDollar,
        double? SelfEmploymentTax, double? IncomeTaxEstimate, double? SetAside, double? SetAsidePercent,
        bool OverWageBase, bool OverAdditionalMedicare);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var i = vector.Input;

        var r = PaycheckTaxCalculator.Calculate(new PaycheckInput(
            i.Type == "1099" ? WorkerType.Contractor1099 : WorkerType.W2,
            double.TryParse(i.Pay, NumberStyles.Float, CultureInfo.InvariantCulture, out var pay) ? pay : 0,
            i.Frequency switch
            {
                "biweekly" => PayFrequency.Biweekly,
                "semimonthly" => PayFrequency.Semimonthly,
                "monthly" => PayFrequency.Monthly,
                _ => PayFrequency.Weekly,
            },
            i.Status switch
            {
                "married" => FilingStatus.MarriedJointly,
                "headOfHousehold" => FilingStatus.HeadOfHousehold,
                _ => FilingStatus.Single,
            }), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        AssertMoney(e.IncomeTax, r.IncomeTax, tol);
        AssertMoney(e.SocialSecurity, r.SocialSecurity, tol);
        AssertMoney(e.Medicare, r.Medicare, tol);
        AssertMoney(e.TotalTax, r.TotalTax, tol);
        AssertMoney(e.TakeHome, r.TakeHome, tol);
        Assert.Equal(e.CentsPerDollar, r.CentsPerDollar);
        AssertMoney(e.SelfEmploymentTax, r.SelfEmploymentTax, tol);
        AssertMoney(e.IncomeTaxEstimate, r.IncomeTaxEstimate, tol);
        AssertMoney(e.SetAside, r.SetAside, tol);
        AssertMoney(e.SetAsidePercent, r.SetAsidePercent, 0.0001);
        Assert.Equal(e.OverWageBase, r.OverWageBase);
        Assert.Equal(e.OverAdditionalMedicare, r.OverAdditionalMedicare);
    }

    [Fact]
    public void Tax_data_is_for_the_year_the_page_says()
    {
        Assert.Equal(TaxTables.CurrentYear, Tables.Year);
        Assert.All(Tables.Schedules.Values, rows => Assert.Equal(8, rows.Count));
        Assert.Contains("p15t", Tables.Sources.Keys);
    }

    private static void AssertMoney(double? expected, double? actual, double tolerance)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }
        Assert.NotNull(actual);
        Assert.Equal(expected.Value, actual!.Value, tolerance);
    }
}
