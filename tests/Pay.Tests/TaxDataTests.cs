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

    private static IReadOnlyList<string> CheckState(string file, string json) =>
        TaxData.Validate(2026, new Dictionary<string, string> { ["2026/sources.json"] = Sources, [$"2026/states/{file}"] = json });

    [Fact]
    public void Accepts_a_state_file()
    {
        Assert.Empty(CheckState("tx.json", """{ "taxYear": 2026, "code": "TX", "name": "Texas", "method": "none", "source": "p15", "programs": [] }"""));
    }

    [Fact]
    public void Rejects_a_state_code_that_does_not_match_the_file()
    {
        var errors = CheckState("tx.json", """{ "taxYear": 2026, "code": "FL", "name": "Texas", "method": "none", "source": "p15" }""");
        Assert.Contains(errors, e => e.Contains("code must be \"TX\""));
    }

    [Fact]
    public void Rejects_an_unknown_state_method()
    {
        var errors = CheckState("tx.json", """{ "taxYear": 2026, "code": "TX", "name": "Texas", "method": "zero", "source": "p15" }""");
        Assert.Contains(errors, e => e.Contains("method must be one of"));
    }

    [Fact]
    public void Rejects_a_state_without_a_source_or_with_an_unsourced_note()
    {
        var errors = CheckState("tx.json", """{ "taxYear": 2026, "code": "TX", "name": "Texas", "method": "none", "notes": [{ "text": "x" }] }""");
        Assert.Contains(errors, e => e.Contains("names no source"));
        Assert.Contains(errors, e => e.Contains("notes[0] needs text and a source"));
    }

    [Fact]
    public void Rejects_a_program_without_a_rate_or_with_an_unknown_exclusion()
    {
        var errors = CheckState("ak.json", """
            { "taxYear": 2026, "code": "AK", "name": "Alaska", "method": "none", "source": "p15",
              "programs": [{ "id": "ui", "name": "UI", "source": "p15", "wages": { "excludes": ["k401", "roth"] } }] }
            """);
        Assert.Contains(errors, e => e.Contains("programs[0] needs a rate"));
        Assert.Contains(errors, e => e.Contains("excludes \"roth\""));
    }

    [Fact]
    public void Rejects_an_employee_share_outside_zero_to_one()
    {
        var errors = CheckState("wa.json", """
            { "taxYear": 2026, "code": "WA", "name": "Washington", "method": "none", "source": "p15",
              "programs": [{ "id": "pfml", "name": "Paid Leave", "source": "p15", "rate": 0.0113, "employeeShare": 71.43, "wages": { "excludes": [] } }] }
            """);
        Assert.Contains(errors, e => e.Contains("employeeShare must be"));
    }

    [Fact]
    public void Rejects_a_program_without_its_wages_rule()
    {
        var errors = CheckState("ak.json", """
            { "taxYear": 2026, "code": "AK", "name": "Alaska", "method": "none", "source": "p15",
              "programs": [{ "id": "ui", "name": "UI", "source": "p15", "rate": 0.005 }] }
            """);
        Assert.Contains(errors, e => e.Contains("needs wages.excludes"));
    }

    [Fact]
    public void Rejects_an_hourly_note_without_a_source()
    {
        var errors = CheckState("tx.json", """{ "taxYear": 2026, "code": "TX", "name": "Texas", "method": "none", "source": "p15", "hourlyNote": { "text": "x" } }""");
        Assert.Contains(errors, e => e.Contains("hourlyNote needs text and a source"));
    }

    [Fact]
    public void State_figures_match_the_independent_reference()
    {
        var tables = TaxTables.Load();
        var path = Path.Combine(AppContext.BaseDirectory, "test-vectors", "states.json");
        var reference = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["states"]!.AsObject();
        Assert.Equal(reference.Select(s => s.Key).Order(), tables.States.Keys.Order());
        foreach (var (code, r) in reference)
        {
            var s = tables.States[code];
            Assert.Equal((string)r!["method"]!, s.Method);
            Assert.Equal((double)r["medianAnnual"]!, s.Wages!.MedianAnnual);
            Assert.Equal((double)r["medianHourly"]!, s.Wages.MedianHourly);
            Assert.Equal((double)r["employment"]!, s.Wages.Employment);
            Assert.Equal((double)r["minimumWage"]!, s.MinimumWage!.Hourly);
        }
    }

    [Fact]
    public void Load_puts_each_state_under_its_code()
    {
        var states = TaxData.Load(TaxTables.CurrentYear)["states"]!.AsObject();
        Assert.Equal(["AK", "FL", "NH", "NV", "SD", "TN", "TX", "WA", "WY"], states.Select(s => s.Key).Order());
        Assert.Equal("Texas", (string)states["TX"]!["name"]!);
    }

    [Fact]
    public void Rejects_malformed_json()
    {
        var errors = Check("""{ "taxYear": 2026, "socialSecurity": { "rate": 0.062 """);
        Assert.Contains(errors, e => e.StartsWith("2026/fica.json:"));
    }
}
