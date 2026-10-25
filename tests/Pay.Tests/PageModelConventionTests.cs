using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Pay.Tests;

/// <summary>
/// Razor Pages treats every public PageModel method whose name starts with "On" as a page handler, so a helper named
/// OnePost or OneTube makes the page throw at request time (it happened twice). This keeps such names out.
/// </summary>
public class PageModelConventionTests
{
    private static readonly Regex Handler = new("^On(Get|Post)(Async)?$");

    [Fact]
    public void Page_models_declare_no_helper_methods_named_like_handlers()
    {
        var offenders = typeof(Pay.Web.Site.SiteCatalog).Assembly.GetTypes()
            .Where(t => typeof(PageModel).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && m.Name.StartsWith("On", StringComparison.Ordinal) && !Handler.IsMatch(m.Name))
                .Select(m => $"{t.Name}.{m.Name}"))
            .ToList();

        Assert.True(offenders.Count == 0, "Rename these; Razor would treat them as page handlers: " + string.Join(", ", offenders));
    }
}
