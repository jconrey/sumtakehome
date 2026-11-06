using Pay.Core;

namespace Pay.Tests;

public class OvertimeDeductionCalculatorTests
{
    private const string VectorName = "overtime-deduction";
    private static readonly IReadOnlyDictionary<int, AnnualTax> Years = AnnualTax.Years.ToDictionary(y => y, AnnualTax.Load);
    private static readonly double FederalMultiple = TaxTables.Load().OvertimeMultiplier;

    /// <summary>Entries as typed (strings, so blank and non-numeric entries are tested too).</summary>
    public sealed record VectorInput(int? Year, string? Status, string? Known, string? Rate, string? Hours, string? Weeks, string? Magi);

    public sealed record VectorExpected(
        int Year, string Status, bool Eligible, double Qualified, double Cap, double Limited, double Reduction, double Deduction,
        double StandardDeduction, double TaxableBefore, double TaxableAfter, double TaxBefore, double TaxAfter, double TaxSaved,
        double MarginalRate, List<PaycheckTaxCalculatorTests.VectorStep> Trace);

    public static TheoryData<string> Cases => TestVectors.CaseNames<VectorInput, VectorExpected>(VectorName);

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matches_shared_test_vector(string caseName)
    {
        var file = TestVectors.Load<VectorInput, VectorExpected>(VectorName);
        var vector = file.Cases.Single(c => c.Name == caseName);
        var r = OvertimeDeductionCalculator.Calculate(ToInput(vector.Input), Years, FederalMultiple);

        var e = vector.Expected;
        var tol = file.Tolerance;
        Assert.Equal(e.Year, r.Year);
        Assert.Equal(e.Status, StatusKey(r.Status));
        Assert.Equal(e.Eligible, r.Eligible);
        foreach (var (want, got, name) in new[]
        {
            (e.Qualified, r.Qualified, "qualified"), (e.Cap, r.Cap, "cap"), (e.Limited, r.Limited, "limited"),
            (e.Reduction, r.Reduction, "reduction"), (e.Deduction, r.Deduction, "deduction"),
            (e.StandardDeduction, r.StandardDeduction, "standardDeduction"), (e.TaxableBefore, r.TaxableBefore, "taxableBefore"),
            (e.TaxableAfter, r.TaxableAfter, "taxableAfter"), (e.TaxBefore, r.TaxBefore, "taxBefore"),
            (e.TaxAfter, r.TaxAfter, "taxAfter"), (e.TaxSaved, r.TaxSaved, "taxSaved"),
        })
        {
            Assert.True(Math.Abs(want - got) <= tol, $"{name}: expected {want}, got {got}");
        }
        Assert.Equal(e.MarginalRate, r.MarginalRate, 1e-9);
        Assert.Equal(e.Trace.Select(s => s.Id), r.Trace.Select(s => s.Id));
        foreach (var (want, got) in e.Trace.Zip(r.Trace))
        {
            Assert.Equal(want.Source, got.Source);
            Assert.True(Math.Abs(want.Amount - got.Amount) <= tol, $"{got.Id}: expected {want.Amount}, got {got.Amount}");
        }
    }

    [Fact]
    public void Both_filing_years_have_data()
    {
        Assert.Equal([2025, 2026], AnnualTax.Years);
    }

    public static string StatusKey(ReturnStatus s) => s switch
    {
        ReturnStatus.MarriedJointly => "married",
        ReturnStatus.HeadOfHousehold => "headOfHousehold",
        ReturnStatus.MarriedSeparately => "marriedSeparately",
        _ => "single",
    };

    /// <summary>A vector's input as the engine's input (shared with the page tests).</summary>
    public static OvertimeDeductionInput ToInput(VectorInput i) => new(
        i.Year ?? 0,
        i.Status switch
        {
            "married" => ReturnStatus.MarriedJointly,
            "headOfHousehold" => ReturnStatus.HeadOfHousehold,
            "marriedSeparately" => ReturnStatus.MarriedSeparately,
            _ => ReturnStatus.Single,
        },
        i.Known is null ? null : PaycheckTaxCalculatorTests.Number(i.Known),
        PaycheckTaxCalculatorTests.Number(i.Rate),
        PaycheckTaxCalculatorTests.Number(i.Hours),
        PaycheckTaxCalculatorTests.Number(i.Weeks),
        PaycheckTaxCalculatorTests.Number(i.Magi));
}
