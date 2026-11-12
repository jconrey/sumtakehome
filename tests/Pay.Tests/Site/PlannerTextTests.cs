using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the time-off planner wording in PlannerText.cs against data/test-vectors/pto-planner-text.json, the same file
/// the Node tests check pto-planner-text.js against.
/// </summary>
public class PlannerTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(
        string PlannerCase, string Answer, List<List<string>> BreakRows, List<List<string>> IdeaRows,
        List<List<string>> HolidayRows, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "pto-planner-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.PlannerCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string plannerCase)
    {
        var c = Load().Single(x => x.PlannerCase == plannerCase);
        var vector = TestVectors.Load<TimeOffPlannerTests.VectorInput, TimeOffPlannerTests.VectorExpected>("pto-planner")
            .Cases.Single(v => v.Name == plannerCase);
        var input = TimeOffPlannerTests.ToInput(vector.Input);
        var r = TimeOffPlanner.Calculate(input, Tables.Holidays);
        var hpd = Units.NonNegative(input.HoursPerDay);

        Assert.Equal(c.Answer, PlannerText.Answer(r, hpd));
        Assert.Equal(c.BreakRows, PlannerText.BreakRows(r));
        Assert.Equal(c.IdeaRows, PlannerText.IdeaRows(r).Take(c.IdeaRows.Count));
        Assert.Equal(c.HolidayRows, PlannerText.HolidayRows(r).Take(c.HolidayRows.Count));
        Assert.Equal(c.Notes, PlannerText.Notes(r, hpd));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }
}
