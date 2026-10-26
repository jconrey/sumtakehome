using System.Globalization;
using Pay.Core;

namespace Pay.Tests;

public class PaycheckTaxCalculatorTests
{
    private const string VectorName = "federal";
    private static readonly TaxTables Tables = TaxTables.Load();

    public sealed record VectorInput(string Type, string Pay, string Frequency, string Status, VectorW4? W4, VectorPretax? Pretax, VectorHourly? Hourly, string? AnnualPay, string? State);

    /// <summary>Hourly rate and hours per week as typed.</summary>
    public sealed record VectorHourly(string? Rate, string? HoursPerWeek);

    /// <summary>Pre-tax deductions as typed.</summary>
    public sealed record VectorPretax(string? K401, string? Hsa, string? Section125);

    /// <summary>Form W-4 entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorW4(bool? Step2, string? Step3, string? Step4a, string? Step4b, string? Step4c);

    public sealed record VectorExpected(
        double GrossPay, double? OvertimePay,
        double? IncomeTax, double? SocialSecurity, double? Medicare, double? TotalTax, double? TakeHome, int? CentsPerDollar,
        double? PretaxDeductions, double? StateIncomeTax,
        double? SelfEmploymentTax, double? IncomeTaxEstimate, double? SetAside, double? SetAsidePercent,
        bool OverWageBase, bool OverAdditionalMedicare, List<VectorStep> Trace,
        List<VectorProgram> Programs, double? ProgramsTotal);

    public sealed record VectorProgram(string Id, double Amount, bool OverWageBase);

    public sealed record VectorStep(string Id, double Amount, string? Source);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = PaycheckTaxCalculator.Calculate(ToInput(vector.Input), Tables);

        var e = vector.Expected;
        var tol = file.Tolerance;
        AssertMoney(e.GrossPay, r.GrossPay, tol);
        AssertMoney(e.OvertimePay, r.OvertimePay, tol);
        AssertMoney(e.IncomeTax, r.IncomeTax, tol);
        AssertMoney(e.SocialSecurity, r.SocialSecurity, tol);
        AssertMoney(e.Medicare, r.Medicare, tol);
        AssertMoney(e.TotalTax, r.TotalTax, tol);
        AssertMoney(e.TakeHome, r.TakeHome, tol);
        Assert.Equal(e.CentsPerDollar, r.CentsPerDollar);
        AssertMoney(e.PretaxDeductions, r.PretaxDeductions, tol);
        AssertMoney(e.StateIncomeTax, r.StateIncomeTax, tol);
        AssertMoney(e.SelfEmploymentTax, r.SelfEmploymentTax, tol);
        AssertMoney(e.IncomeTaxEstimate, r.IncomeTaxEstimate, tol);
        AssertMoney(e.SetAside, r.SetAside, tol);
        AssertMoney(e.SetAsidePercent, r.SetAsidePercent, 0.0001);
        Assert.Equal(e.OverWageBase, r.OverWageBase);
        Assert.Equal(e.OverAdditionalMedicare, r.OverAdditionalMedicare);
        Assert.Equal(e.Programs.Select(g => g.Id), r.Programs.Select(g => g.Id));
        foreach (var (want, got) in e.Programs.Zip(r.Programs))
        {
            AssertMoney(want.Amount, got.Amount, tol);
            Assert.Equal(want.OverWageBase, got.OverWageBase);
        }
        AssertMoney(e.ProgramsTotal, r.ProgramsTotal, tol);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Fact]
    public void Tax_data_is_for_the_year_the_page_says()
    {
        Assert.Equal(TaxTables.CurrentYear, Tables.Year);
        Assert.All(Tables.Standard.Schedules.Values, rows => Assert.Equal(8, rows.Count));
        Assert.All(Tables.Step2Checked.Schedules.Values, rows => Assert.Equal(8, rows.Count));
        Assert.All(Tables.Step2Checked.Line1g.Values, amount => Assert.Equal(0, amount));
        Assert.Contains("p15t", Tables.Sources.Keys);
    }

    /// <summary>A vector's input as the engine's input (shared with the page text tests).</summary>
    public static PaycheckInput ToInput(VectorInput i) => new PaycheckInput(
        i.Type == "1099" ? WorkerType.Contractor1099 : WorkerType.W2,
        Number(i.Pay),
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
        },
        i.W4 is null ? null : new W4(i.W4.Step2 == true, Number(i.W4.Step3), Number(i.W4.Step4a), Number(i.W4.Step4b), Number(i.W4.Step4c)),
        i.Pretax is null ? null : new PretaxDeductions(Number(i.Pretax.K401), Number(i.Pretax.Hsa), Number(i.Pretax.Section125)),
        i.Hourly is null ? null : new HourlyPay(Number(i.Hourly.Rate), Number(i.Hourly.HoursPerWeek)),
        i.AnnualPay is null ? null : Number(i.AnnualPay),
        i.State);

    /// <summary>What a form field holds: blank or non-numeric is zero (negatives are left for the engine to clean up).</summary>
    public static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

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
