using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the page wording in PaycheckText.cs against data/test-vectors/paycheck-text.json, the same file the Node tests
/// check paycheck-text.js against, so live results read the same as the server render.
/// </summary>
public class PaycheckTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(
        string FederalCase, bool Hourly, string? State, string PrimaryLabel, string Primary, string Answer, string ShareOfPay,
        List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "paycheck-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.FederalCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string federalCase)
    {
        var c = Load().Single(x => x.FederalCase == federalCase);
        var vector = TestVectors.Load<PaycheckTaxCalculatorTests.VectorInput, PaycheckTaxCalculatorTests.VectorExpected>("federal")
            .Cases.Single(v => v.Name == federalCase);
        var input = PaycheckTaxCalculatorTests.ToInput(vector.Input);
        var r = PaycheckTaxCalculator.Calculate(input, Tables);
        var state = c.State is null ? null : Tables.States[c.State];

        Assert.Equal(c.PrimaryLabel, PaycheckText.PrimaryLabel(input.Type));
        Assert.Equal(c.Primary, PaycheckText.PrimaryText(input.Type, r));
        Assert.Equal(c.Answer, PaycheckText.AnswerText(input.Type, input.Frequency, r, state));
        Assert.Equal(c.ShareOfPay, PaycheckText.ShareOfPayText(input.Type, r, state));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), PaycheckText.Lines(input.Type, r, Tables, state));
        Assert.Equal(c.Notes, PaycheckText.Notes(input.Type, input.Frequency, c.Hourly, r, Tables, state));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r, Labels).Count);
    }

    [Fact]
    public void Number_text()
    {
        Assert.Equal("19.06", NumberText.Format(19.055, 2));
        Assert.Equal("−20", NumberText.Format(-20, 0));
        Assert.Equal("$1,234.50", NumberText.Money(1234.5));
        Assert.Equal("−$12.30", NumberText.Money(-12.3));
        Assert.Equal("$184,500", NumberText.Dollars(184500));
        Assert.Equal("1.45%", NumberText.Percent(0.0145));
        Assert.Equal("12%", NumberText.Percent(0.12));
    }
}
