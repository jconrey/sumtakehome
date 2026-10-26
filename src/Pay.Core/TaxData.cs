using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pay.Core;

/// <summary>
/// The tax-data files for each year: data/tax/&lt;year&gt;/**/*.json, embedded. Merges a year's files into one JSON
/// object (each file's top-level sections side by side; sources.json supplies "sources"; each states/&lt;code&gt;.json
/// becomes states.&lt;CODE&gt;), which TaxTables reads and pages inline for the JavaScript. tests/js/tax-data.js merges the same way for the Node tests.
/// </summary>
public static class TaxData
{
    private const string Prefix = "Pay.Core.tax/";
    private const string SourcesFile = "sources.json";
    private const string StatesFolder = "states/";
    private static readonly HashSet<string> NotSections = ["_comment", "taxYear"];
    /// <summary>How a state's file says it taxes wages (see the tax-data model in docs/architecture.md).</summary>
    public static readonly IReadOnlySet<string> StateMethods = new HashSet<string> { "none", "flat", "brackets", "custom" };

    /// <summary>"2026/states/tx.json" → "TX"; null for any other file.</summary>
    private static string? StateCode(int year, string path) =>
        path.StartsWith($"{year}/{StatesFolder}", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal)
            ? Path.GetFileNameWithoutExtension(path).ToUpperInvariant()
            : null;

    /// <summary>Every embedded file, keyed by its path under data/tax ("2026/federal.json").</summary>
    public static IReadOnlyDictionary<string, string> Files { get; } = ReadEmbeddedFiles();

    public static IEnumerable<int> Years => Files.Keys
        .Select(p => int.Parse(p[..p.IndexOf('/')], CultureInfo.InvariantCulture))
        .Distinct()
        .Order();

    /// <summary>The year's files merged into one object. Throws if any file fails <see cref="Validate"/>.</summary>
    public static JsonObject Load(int year)
    {
        var errors = Validate(year);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException($"Tax data for {year} is invalid:\n" + string.Join("\n", errors));
        }

        var merged = new JsonObject { ["taxYear"] = year };
        var states = new JsonObject();
        foreach (var (path, json) in FilesFor(year, Files))
        {
            if (StateCode(year, path) is { } code)
            {
                var state = new JsonObject();
                foreach (var (key, value) in JsonNode.Parse(json)!.AsObject())
                {
                    if (!NotSections.Contains(key)) state[key] = value?.DeepClone();
                }
                states[code] = state;
                continue;
            }
            foreach (var (key, value) in JsonNode.Parse(json)!.AsObject())
            {
                if (!NotSections.Contains(key))
                {
                    merged[key] = value?.DeepClone();
                }
            }
        }
        merged["states"] = states;
        return merged;
    }

    /// <summary>
    /// Everything wrong with a year's files: unparsable JSON, a taxYear that doesn't match the folder, a section
    /// defined in two files, a source missing its title, https URL, publisher or retrieved date, a number that no
    /// enclosing object attributes to a source in sources.json, or a state file whose code doesn't match its name, whose
    /// method is unknown, or which names no source.
    /// </summary>
    public static IReadOnlyList<string> Validate(int year) => Validate(year, Files);

    /// <summary>Validates a year within <paramref name="files"/> (paths under data/tax, as in <see cref="Files"/>).</summary>
    public static IReadOnlyList<string> Validate(int year, IReadOnlyDictionary<string, string> files)
    {
        var errors = new List<string>();
        var yearFiles = FilesFor(year, files).ToList();
        if (yearFiles.Count == 0)
        {
            return [$"{year}: no files"];
        }

        var parsed = new List<(string Path, JsonObject Root)>();
        foreach (var (path, json) in yearFiles)
        {
            try
            {
                if (JsonNode.Parse(json) is JsonObject root)
                {
                    parsed.Add((path, root));
                }
                else
                {
                    errors.Add($"{path}: not a JSON object");
                }
            }
            catch (JsonException e)
            {
                errors.Add($"{path}: {e.Message}");
            }
        }

        var sourceKeys = new HashSet<string>();
        var sourcesFile = parsed.FirstOrDefault(f => f.Path == $"{year}/{SourcesFile}");
        if (sourcesFile.Root?["sources"] is JsonObject sources)
        {
            foreach (var (key, node) in sources)
            {
                sourceKeys.Add(key);
                foreach (var field in new[] { "title", "url", "publisher", "retrieved" })
                {
                    if (string.IsNullOrWhiteSpace(Text(node?[field])))
                    {
                        errors.Add($"{sourcesFile.Path}: source \"{key}\" has no {field}");
                    }
                }
                if (Text(node?["url"]) is { } url && !url.StartsWith("https://", StringComparison.Ordinal))
                {
                    errors.Add($"{sourcesFile.Path}: source \"{key}\" url is not https");
                }
                if (Text(node?["retrieved"]) is { } date
                    && !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                {
                    errors.Add($"{sourcesFile.Path}: source \"{key}\" retrieved is not yyyy-MM-dd");
                }
            }
        }
        else
        {
            errors.Add($"{year}/{SourcesFile}: missing, or has no \"sources\" object");
        }

        var sectionOwner = new Dictionary<string, string>();
        foreach (var (path, root) in parsed)
        {
            if (root["taxYear"] is not JsonValue v || !v.TryGetValue<int>(out var taxYear) || taxYear != year)
            {
                errors.Add($"{path}: taxYear must be {year}");
            }
            if (StateCode(year, path) is { } code)
            {
                CheckState(root, code, path, sourceKeys, errors);
                continue;
            }
            foreach (var (key, node) in root)
            {
                if (NotSections.Contains(key))
                {
                    continue;
                }
                if (!sectionOwner.TryAdd(key, path))
                {
                    errors.Add($"{path}: section \"{key}\" is also defined in {sectionOwner[key]}");
                }
                if (path != sourcesFile.Path)
                {
                    CheckSourced(node, key, null, path, sourceKeys, errors);
                }
            }
        }
        return errors;
    }

    /// <summary>A state file: its code matches the file name, its method is known, it names a source, and so does each note.</summary>
    private static void CheckState(JsonObject root, string code, string path, HashSet<string> keys, List<string> errors)
    {
        if (Text(root["code"]) != code)
        {
            errors.Add($"{path}: code must be \"{code}\" to match the file name");
        }
        if (string.IsNullOrWhiteSpace(Text(root["name"])))
        {
            errors.Add($"{path}: has no name");
        }
        if (Text(root["method"]) is not { } method || !StateMethods.Contains(method))
        {
            errors.Add($"{path}: method must be one of {string.Join(", ", StateMethods)}");
        }
        if (root["source"] is null)
        {
            errors.Add($"{path}: names no source");
        }
        if (root["hourlyNote"] is { } hourlyNote
            && (string.IsNullOrWhiteSpace(Text(hourlyNote["text"])) || hourlyNote["source"] is null))
        {
            errors.Add($"{path}: hourlyNote needs text and a source");
        }
        if (root["programs"] is JsonArray programs)
        {
            string[] deductions = ["k401", "hsa", "section125"];
            for (var i = 0; i < programs.Count; i++)
            {
                var g = programs[i];
                if (string.IsNullOrWhiteSpace(Text(g?["id"])) || string.IsNullOrWhiteSpace(Text(g?["name"])))
                {
                    errors.Add($"{path}: programs[{i}] needs an id and a name");
                }
                if (g?["rate"] is not JsonValue rate || rate.GetValueKind() != JsonValueKind.Number)
                {
                    errors.Add($"{path}: programs[{i}] needs a rate");
                }
                if (g?["employeeShare"] is { } share
                    && (share is not JsonValue sv || !sv.TryGetValue<double>(out var sd) || sd <= 0 || sd > 1))
                {
                    errors.Add($"{path}: programs[{i}] employeeShare must be a number above 0 and at most 1");
                }
                if (g?["wages"]?["excludes"] is not JsonArray excludes)
                {
                    errors.Add($"{path}: programs[{i}] needs wages.excludes (the pre-tax deductions it leaves out, or [])");
                }
                else if (excludes.Select(Text).FirstOrDefault(x => x is null || !deductions.Contains(x)) is { } bad)
                {
                    errors.Add($"{path}: programs[{i}] excludes \"{bad}\", which isn't one of {string.Join(", ", deductions)}");
                }
            }
        }
        if (root["notes"] is JsonArray notes)
        {
            for (var i = 0; i < notes.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(Text(notes[i]?["text"])) || notes[i]?["source"] is null)
                {
                    errors.Add($"{path}: notes[{i}] needs text and a source");
                }
            }
        }
        CheckSourced(root, $"states.{code}", null, path, keys, errors);
    }

    /// <summary>Every number must sit inside an object (or one of its parents) whose "source" is a known key.</summary>
    private static void CheckSourced(JsonNode? node, string at, string? source, string path, HashSet<string> keys, List<string> errors)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["source"] is { } s)
                {
                    source = Text(s);
                    if (source is null || !keys.Contains(source))
                    {
                        errors.Add($"{path}: {at}.source \"{s.ToJsonString()}\" is not a key in sources.json");
                    }
                }
                foreach (var (key, child) in obj)
                {
                    CheckSourced(child, $"{at}.{key}", source, path, keys, errors);
                }
                break;
            case JsonArray arr:
                for (var i = 0; i < arr.Count; i++)
                {
                    CheckSourced(arr[i], $"{at}[{i}]", source, path, keys, errors);
                }
                break;
            case JsonValue value when value.GetValueKind() == JsonValueKind.Number && source is null:
                errors.Add($"{path}: {at} has no source");
                break;
        }
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static IEnumerable<KeyValuePair<string, string>> FilesFor(int year, IReadOnlyDictionary<string, string> files) =>
        files.Where(f => f.Key.StartsWith($"{year}/", StringComparison.Ordinal)).OrderBy(f => f.Key, StringComparer.Ordinal);

    private static Dictionary<string, string> ReadEmbeddedFiles()
    {
        var assembly = typeof(TaxData).Assembly;
        var files = new Dictionary<string, string>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            // MSBuild's RecursiveDir uses the build machine's separator.
            files[name[Prefix.Length..].Replace('\\', '/')] = reader.ReadToEnd();
        }
        return files;
    }
}
