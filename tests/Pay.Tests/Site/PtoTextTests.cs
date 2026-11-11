using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the PTO page wording in PtoText.cs against data/test-vectors/pto-text.json, the same file the Node tests
/// check pto-text.js against.
/// </summary>
public class PtoTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string PtoCase, string Answer, List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "pto-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.PtoCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string ptoCase)
    {
        var c = Load().Single(x => x.PtoCase == ptoCase);
        var vector = TestVectors.Load<PtoCalculatorTests.VectorInput, PtoCalculatorTests.VectorExpected>("pto")
            .Cases.Single(v => v.Name == ptoCase);
        var input = PtoCalculatorTests.ToInput(vector.Input);
        var r = PtoCalculator.Calculate(input, Tables);
        var rate = Math.Max(0, input.Rate);

        Assert.Equal(c.Answer, PtoText.AnswerText(r));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), PtoText.Lines(r, rate, input.Frequency));
        Assert.Equal(c.Notes, PtoText.Notes(r, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
