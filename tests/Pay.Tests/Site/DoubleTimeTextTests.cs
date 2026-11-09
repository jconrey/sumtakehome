using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the double time page wording in DoubleTimeText.cs against data/test-vectors/double-time-text.json, the same
/// file the Node tests check double-time-text.js against.
/// </summary>
public class DoubleTimeTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string DoubleTimeCase, string Answer, List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "double-time-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.DoubleTimeCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string doubleTimeCase)
    {
        var c = Load().Single(x => x.DoubleTimeCase == doubleTimeCase);
        var vector = TestVectors.Load<DoubleTimeCalculatorTests.VectorInput, DoubleTimeCalculatorTests.VectorExpected>("double-time")
            .Cases.Single(v => v.Name == doubleTimeCase);
        var input = DoubleTimeCalculatorTests.ToInput(vector.Input);
        var r = DoubleTimeCalculator.Calculate(input, Tables);
        var rate = Math.Max(0, input.Rate);

        Assert.Equal(c.Answer, DoubleTimeText.AnswerText(r, rate));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), DoubleTimeText.Lines(r, rate));
        Assert.Equal(c.Notes, DoubleTimeText.Notes(r, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
