using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the 1099 tax calculator wording in ContractorTaxText.cs against data/test-vectors/contractor-tax-text.json, the
/// same file the Node tests check contractor-tax-text.js against.
/// </summary>
public class ContractorTaxTextTests
{
    private static readonly ContractorTaxData Data = ContractorTaxData.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string Case, string Answer, List<List<string>> Lines, List<List<string>> Schedule, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "contractor-tax-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.Case));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string name)
    {
        var c = Load().Single(x => x.Case == name);
        var vector = TestVectors.Load<ContractorTaxCalculatorTests.VectorInput, ContractorTaxCalculatorTests.VectorExpected>("contractor-tax")
            .Cases.Single(v => v.Name == name);
        var r = ContractorTaxCalculator.Calculate(ContractorTaxCalculatorTests.ToInput(vector.Input), Data);

        Assert.Equal(c.Answer, ContractorTaxText.AnswerText(r, Data.Tables.Year));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), ContractorTaxText.Lines(r));
        Assert.Equal(c.Schedule.Select(l => (l[0], l[1])), ContractorTaxText.Schedule(r, Data));
        Assert.Equal(c.Notes, ContractorTaxText.Notes(r, Data));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
