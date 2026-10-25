using Pay.Core;

namespace Pay.Tests;

public class TaxDataTests
{
    public static TheoryData<int> Years => new(TaxData.Years);

    [Theory]
    [MemberData(nameof(Years))]
    public void Every_year_is_sourced_and_well_formed(int year)
    {
        Assert.Empty(TaxData.Validate(year));
    }

    [Fact]
    public void The_current_year_has_data()
    {
        Assert.Contains(TaxTables.CurrentYear, TaxData.Years);
    }

    [Fact]
    public void Load_merges_the_years_files_into_one_object()
    {
        var merged = TaxData.Load(TaxTables.CurrentYear);

        Assert.Equal(TaxTables.CurrentYear, (int)merged["taxYear"]!);
        foreach (var section in new[] { "sources", "payPeriods", "withholding", "estimatedTax", "socialSecurity", "medicare", "selfEmployment" })
        {
            Assert.NotNull(merged[section]);
        }
        Assert.Null(merged["_comment"]);
    }

    // The checks below run the validator on small hand-made files to prove it rejects each kind of mistake.

    private const string Sources = """
        { "taxYear": 2026, "sources": { "p15": { "title": "Pub 15", "url": "https://www.irs.gov/publications/p15", "publisher": "IRS", "retrieved": "2026-10-25" } } }
        """;

    private static IReadOnlyList<string> Check(string fica, string sources = Sources) =>
        TaxData.Validate(2026, new Dictionary<string, string> { ["2026/sources.json"] = sources, ["2026/fica.json"] = fica });

    [Fact]
    public void Accepts_a_sourced_file()
    {
        Assert.Empty(Check("""{ "taxYear": 2026, "socialSecurity": { "source": "p15", "rate": 0.062, "caps": [1, 2] } }"""));
    }

    [Fact]
    public void Accepts_a_number_sourced_by_a_parent_object()
    {
        Assert.Empty(Check("""{ "taxYear": 2026, "medicare": { "source": "p15", "additional": { "rate": 0.009 } } }"""));
    }

    [Fact]
    public void Rejects_a_number_without_a_source()
    {
        var errors = Check("""{ "taxYear": 2026, "socialSecurity": { "rate": 0.062 } }""");
        Assert.Contains(errors, e => e.Contains("socialSecurity.rate has no source"));
    }

    [Fact]
    public void Rejects_a_source_key_missing_from_sources_json()
    {
        var errors = Check("""{ "taxYear": 2026, "socialSecurity": { "source": "p99", "rate": 0.062 } }""");
        Assert.Contains(errors, e => e.Contains("\"p99\"") && e.Contains("not a key"));
    }

    [Fact]
    public void Rejects_a_tax_year_that_does_not_match_the_folder()
    {
        var errors = Check("""{ "taxYear": 2025, "socialSecurity": { "source": "p15", "rate": 0.062 } }""");
        Assert.Contains(errors, e => e.Contains("fica.json: taxYear must be 2026"));
    }

    [Fact]
    public void Rejects_a_section_defined_in_two_files()
    {
        var errors = Check("""{ "taxYear": 2026, "sources": { "source": "p15" } }""");
        Assert.Contains(errors, e => e.Contains("section \"sources\" is also defined"));
    }

    [Fact]
    public void Rejects_an_incomplete_source()
    {
        var errors = Check(
            """{ "taxYear": 2026, "socialSecurity": { "source": "p15", "rate": 0.062 } }""",
            """{ "taxYear": 2026, "sources": { "p15": { "title": "Pub 15", "url": "http://irs.gov", "retrieved": "Oct 2026" } } }""");
        Assert.Contains(errors, e => e.Contains("has no publisher"));
        Assert.Contains(errors, e => e.Contains("url is not https"));
        Assert.Contains(errors, e => e.Contains("retrieved is not yyyy-MM-dd"));
    }

    [Fact]
    public void Rejects_malformed_json()
    {
        var errors = Check("""{ "taxYear": 2026, "socialSecurity": { "rate": 0.062 """);
        Assert.Contains(errors, e => e.StartsWith("2026/fica.json:"));
    }
}
