using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the weighted overtime page wording in WeightedOvertimeText.cs against
/// data/test-vectors/weighted-overtime-text.json, the same file the Node tests check weighted-overtime-text.js against.
/// </summary>
public class WeightedOvertimeTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string WeightedCase, string Answer, List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "weighted-overtime-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.WeightedCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string weightedCase)
    {
        var c = Load().Single(x => x.WeightedCase == weightedCase);
        var vector = TestVectors.Load<WeightedOvertimeCalculatorTests.VectorInput, WeightedOvertimeCalculatorTests.VectorExpected>("weighted-overtime")
            .Cases.Single(v => v.Name == weightedCase);
        var r = WeightedOvertimeCalculator.Calculate(WeightedOvertimeCalculatorTests.ToInput(vector.Input), Tables);

        Assert.Equal(c.Answer, WeightedOvertimeText.AnswerText(r, Tables));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), WeightedOvertimeText.Lines(r, Tables));
        Assert.Equal(c.Notes, WeightedOvertimeText.Notes(r, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
