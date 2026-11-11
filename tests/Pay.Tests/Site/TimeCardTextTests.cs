using System.Text.Json;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

/// <summary>
/// Checks the time card page wording in TimeCardText.cs against data/test-vectors/time-card-text.json, the same file
/// the Node tests check time-card-text.js against.
/// </summary>
public class TimeCardTextTests
{
    private static readonly TaxTables Tables = TaxTables.Load();
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public sealed record TextCase(string TimeCardCase, string Answer, List<List<string>> Lines, List<List<string>> DayRows, List<string> Notes);

    private sealed record TextFile(List<TextCase> Cases);

    private static List<TextCase> Load() =>
        JsonSerializer.Deserialize<TextFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "time-card-text.json")), Options)!.Cases;

    public static TheoryData<string> Cases => new(Load().Select(c => c.TimeCardCase));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Reads_like_the_shared_text_vector(string timeCardCase)
    {
        var c = Load().Single(x => x.TimeCardCase == timeCardCase);
        var vector = TestVectors.Load<TimeCardCalculatorTests.VectorInput, TimeCardCalculatorTests.VectorExpected>("time-card")
            .Cases.Single(v => v.Name == timeCardCase);
        var input = TimeCardCalculatorTests.ToInput(vector.Input);
        var r = TimeCardCalculator.Calculate(input, Tables);
        var rate = Math.Max(0, input.Rate);

        Assert.Equal(c.Answer, TimeCardText.AnswerText(r, rate));
        Assert.Equal(c.Lines.Select(l => (l[0], l[1])), TimeCardText.Lines(r, rate, Tables));
        Assert.Equal(c.DayRows.Select(l => (l[0], l[1], l[2], l[3])), TimeCardText.DayRows(r));
        Assert.Equal(c.Notes, TimeCardText.Notes(r, Tables));
        Assert.Equal(r.Trace.Count, PaycheckText.MathRows(r.Trace, Labels).Count);
    }

    [Fact]
    public void Day_totals_read_like_the_page_script()
    {
        var vector = TestVectors.Load<TimeCardCalculatorTests.VectorInput, TimeCardCalculatorTests.VectorExpected>("time-card")
            .Cases.Single(v => v.Name == "A day with only a clock-in isn't counted");
        var r = TimeCardCalculator.Calculate(TimeCardCalculatorTests.ToInput(vector.Input), Tables);
        Assert.Equal(["", "Enter both times to count this day.", "8:00 (8 hours)"], r.Days.Take(3).Select(TimeCardText.DayTotal));
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(45, "0:45")]
    [InlineData(60000, "1,000:00")]
    public void Clock_reads_hours_and_minutes(double minutes, string expected) =>
        Assert.Equal(expected, TimeCardText.Clock(minutes));

    [Theory]
    [InlineData(0, "12:00 AM")]
    [InlineData(720, "12:00 PM")]
    [InlineData(1439, "11:59 PM")]
    [InlineData(1830, "6:30 AM (next day)")]
    public void Time_of_day_is_twelve_hour(double minutes, string expected) =>
        Assert.Equal(expected, TimeCardText.TimeOfDay(minutes));
}
