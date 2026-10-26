using System.Text.Json;

namespace Pay.Web.Site;

/// <summary>How "Show the math" describes one trace step. Format is "money" or "percent".</summary>
public sealed record TraceLabel(string Label, string Formula, string Format);

/// <summary>
/// The wording for every trace step id the paycheck engines emit, from Site/TraceLabels.json (embedded). The server
/// render reads <see cref="Steps"/>; pages inline <see cref="Json"/> for paycheck.js, so both show the same words.
/// </summary>
public sealed class TraceLabels
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public string Json { get; private init; } = "";
    public IReadOnlyDictionary<string, TraceLabel> Steps { get; private init; } = null!;

    public static TraceLabels Load()
    {
        const string name = "Pay.Web.TraceLabels.json";
        using var stream = typeof(TraceLabels).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded resource {name} not found.");
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        using var doc = JsonDocument.Parse(json);
        return new TraceLabels
        {
            Json = json,
            Steps = doc.RootElement.GetProperty("steps").Deserialize<Dictionary<string, TraceLabel>>(Options)!,
        };
    }
}
