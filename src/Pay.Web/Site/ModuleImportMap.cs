using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Pay.Web.Site;

/// <summary>
/// An import map that gives every calculator module a content-hash version, e.g.
/// "/js/calc/units.js" -> "/js/calc/units.js?v=...". Page scripts get their version from asp-append-version, but
/// the modules they import ("./units.js") don't, and /js/* is cached for a day. Without this, a browser holding
/// yesterday's units.js runs today's roof-pitch.js against it, the import fails and the page stops updating.
/// Built from the files on disk, so new modules are covered automatically.
/// </summary>
public sealed class ModuleImportMap(IWebHostEnvironment env, IFileVersionProvider versions)
{
    public const string ModuleFolder = "js/calc";

    public string Json(PathString pathBase)
    {
        var folder = Path.Combine(env.WebRootPath, ModuleFolder);
        var imports = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.js")
                .Select(file => $"/{ModuleFolder}/{Path.GetFileName(file)}")
                .OrderBy(url => url, StringComparer.Ordinal)
                .ToDictionary(url => url, url => versions.AddFileVersionToPath(pathBase, url))
            : [];
        return JsonSerializer.Serialize(new { imports });
    }
}
