using System.Text.Json;

namespace Pay.Tests;

/// <summary>Loads data/test-vectors/*.json, which the Node tests also run against the page JavaScript.</summary>
public static class TestVectors
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static VectorFile<TInput, TExpected> Load<TInput, TExpected>(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "test-vectors", $"{name}.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<VectorFile<TInput, TExpected>>(json, Options)
            ?? throw new InvalidOperationException($"Could not read {path}");
    }

    /// <summary>xUnit theory data: one row per case, named for readable test output.</summary>
    public static TheoryData<string> CaseNames<TInput, TExpected>(string name)
    {
        var data = new TheoryData<string>();
        foreach (var c in Load<TInput, TExpected>(name).Cases)
        {
            data.Add(c.Name);
        }
        return data;
    }
}

public sealed record VectorFile<TInput, TExpected>(double Tolerance, List<VectorCase<TInput, TExpected>> Cases);

public sealed record VectorCase<TInput, TExpected>(string Name, TInput Input, TExpected Expected);
