using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the overtime page wording in OvertimeText.cs against data/test-vectors/overtime-text.json, the same file the
/// Node tests check overtime-text.js against, so live results read the same as the server render.
/// </summary>
public class OvertimeTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string OvertimeCase, string Answer, List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "overtime-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.OvertimeCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string overtimeCase)
    {
        var c = Load().Single(x => x.OvertimeCase == overtimeCase);
        var vector = TestVectors.Load<OvertimeCalculatorTests.VectorInput, OvertimeCalculatorTests.VectorExpected>("overtime")
            .Cases.Single(v => v.Name == overtimeCase);
        var input = OvertimeCalculatorTests.ToInput(vector.Input);
        var r = OvertimeCalculator.Calculate(input, Tables);

        Assert.Equal(c.Answer, OvertimeText.AnswerText(r, input.Rate, Tables));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), OvertimeText.Lines(r, input.Rate, input.Frequency, Tables));
        Assert.Equal(c.Notes, OvertimeText.Notes(r, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }

    [Fact]
    public void Step_values_by_format()
    {
        Assert.Equal("45 hours", PaycheckText.StepValue("hours", 45));
        Assert.Equal("1 hour", PaycheckText.StepValue("hours", 1));
        Assert.Equal("42.5 hours", PaycheckText.StepValue("hours", 42.5));
        Assert.Equal("6.2%", PaycheckText.StepValue("percent", 0.062));
        Assert.Equal("$33.56", PaycheckText.StepValue("money", 33.555));
    }
}
