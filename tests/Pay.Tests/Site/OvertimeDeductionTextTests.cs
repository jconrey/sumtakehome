using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the no-tax-on-overtime page wording in OvertimeDeductionText.cs against
/// data/test-vectors/overtime-deduction-text.json, the same file the Node tests check overtime-deduction-text.js against.
/// </summary>
public class OvertimeDeductionTextTests
{
    private static readonly IReadOnlyDictionary<int, AnnualTax> Years = AnnualTax.Years.ToDictionary(y => y, AnnualTax.Load);
    private static readonly double FederalMultiple = TaxTables.Load().OvertimeMultiplier;
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string Case, string Answer, List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "overtime-deduction-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.Case));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string name)
    {
        var c = Load().Single(x => x.Case == name);
        var vector = TestVectors.Load<OvertimeDeductionCalculatorTests.VectorInput, OvertimeDeductionCalculatorTests.VectorExpected>("overtime-deduction")
            .Cases.Single(v => v.Name == name);
        var r = OvertimeDeductionCalculator.Calculate(OvertimeDeductionCalculatorTests.ToInput(vector.Input), Years, FederalMultiple);

        Assert.Equal(c.Answer, OvertimeDeductionText.AnswerText(r));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), OvertimeDeductionText.Lines(r, Years[r.Year]));
        Assert.Equal(c.Notes, OvertimeDeductionText.Notes(r));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
