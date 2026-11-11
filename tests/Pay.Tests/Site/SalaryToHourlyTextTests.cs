using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the salary to hourly page wording in SalaryToHourlyText.cs against data/test-vectors/salary-to-hourly-text.json,
/// the same file the Node tests check salary-to-hourly-text.js against.
/// </summary>
public class SalaryToHourlyTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string SalaryCase, List<string> Primary, string Answer, List<List<string>> Lines, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "salary-to-hourly-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.SalaryCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string salaryCase)
    {
        var c = Load().Single(x => x.SalaryCase == salaryCase);
        var vector = TestVectors.Load<SalaryToHourlyCalculatorTests.VectorInput, SalaryToHourlyCalculatorTests.VectorExpected>("salary-to-hourly")
            .Cases.Single(v => v.Name == salaryCase);
        var r = SalaryToHourlyCalculator.Calculate(SalaryToHourlyCalculatorTests.ToInput(vector.Input), Tables);

        Assert.Equal((c.Primary[0], c.Primary[1]), SalaryToHourlyText.Primary(r));
        Assert.Equal(c.Answer, SalaryToHourlyText.AnswerText(r));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), SalaryToHourlyText.Lines(r));
        Assert.Equal(c.Notes, SalaryToHourlyText.Notes(r, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
