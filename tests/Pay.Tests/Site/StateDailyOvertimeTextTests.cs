using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the Alaska, Nevada and Colorado overtime page wording in StateOvertimeText.cs against
/// data/test-vectors/state-overtime-text.json, the same file the Node tests check state-overtime-text.js against.
/// </summary>
public class StateDailyOvertimeTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private sealed record TextFile(List<StateOvertimeTextTests.TextCase> Cases);

    private static List<StateOvertimeTextTests.TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "state-overtime-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.CaseName));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string caseName)
    {
        var c = Load().Single(x => x.CaseName == caseName);
        var vector = TestVectors.Load<StateDailyOvertimeTests.VectorInput, StateDailyOvertimeTests.VectorExpected>("state-overtime")
            .Cases.Single(v => v.Name == caseName);
        var input = StateDailyOvertimeTests.ToInput(vector.Input);
        var rule = Tables.StateOvertime[vector.Input.State];
        var r = StateOvertimeCalculator.Calculate(input, rule, Tables);

        Assert.Equal(c.Answer, StateOvertimeText.AnswerText(r));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), StateOvertimeText.Lines(r, input.Rate, rule));
        Assert.Equal(c.Notes, StateOvertimeText.Notes(r, rule, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
