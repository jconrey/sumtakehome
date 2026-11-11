using System.Text.RegularExpressions;
using Pay.Web.Site;

namespace Pay.Tests.Site;

public partial class SiteCatalogTests
{
    // One flat segment of lowercase ASCII words joined by hyphens, no trailing slash.
    [GeneratedRegex("^/[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex UrlShape();

    [Fact]
    public void Urls_are_flat_lowercase_ascii_without_trailing_slash()
    {
        foreach (var calc in SiteCatalog.Calculators) Assert.Matches(UrlShape(), calc.Url);
    }

    [Fact]
    public void Urls_are_unique()
    {
        var duplicates = SiteCatalog.Calculators.GroupBy(c => c.Url).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.Empty(duplicates);
    }

    [Fact]
    public void Every_calculator_belongs_to_a_group()
    {
        foreach (var calc in SiteCatalog.Calculators) Assert.NotNull(SiteCatalog.FindGroup(calc.GroupSlug));
    }

    [Fact]
    public void State_pages_match_the_state_paycheck_search_term()
    {
        foreach (var calc in SiteCatalog.InGroup("states"))
        {
            Assert.EndsWith("-paycheck-calculator", calc.Slug);
            Assert.EndsWith(" paycheck calculator", calc.Name);
        }
    }

    [Fact]
    public void Every_state_page_names_its_state_and_live_ones_have_tax_data()
    {
        var tables = Pay.Core.TaxTables.Load();
        foreach (var calc in SiteCatalog.InGroup("states"))
        {
            Assert.NotNull(calc.StateCode);
            if (!calc.IsLive) continue;
            Assert.True(tables.States.TryGetValue(calc.StateCode!, out var state), $"{calc.Url} is live but {calc.StateCode} has no tax data");
            Assert.Equal(calc.Name, $"{state!.Name} paycheck calculator");
        }
    }

    [Fact]
    public void State_page_descriptions_fit_in_search_results()
    {
        var tables = Pay.Core.TaxTables.Load();
        foreach (var state in tables.States.Values)
        {
            var description = Pay.Web.Pages.StateModel.Description(state, tables.Year);
            Assert.True(description.Length < 160, $"{state.Code}: {description.Length} characters");
        }
    }

    [Fact]
    public void Tool_page_descriptions_fit_in_search_results()
    {
        Assert.True(Pay.Web.Pages.OvertimeModel.Description.Length < 160, $"{Pay.Web.Pages.OvertimeModel.Description.Length} characters");
        Assert.True(Pay.Web.Pages.OvertimeDeductionModel.Description.Length < 160, $"{Pay.Web.Pages.OvertimeDeductionModel.Description.Length} characters");
        Assert.True(Pay.Web.Pages.SalaryToHourlyModel.Description.Length < 160, $"{Pay.Web.Pages.SalaryToHourlyModel.Description.Length} characters");
        Assert.True(Pay.Web.Pages.TimeCardModel.Description.Length < 160, $"{Pay.Web.Pages.TimeCardModel.Description.Length} characters");
        Assert.True(Pay.Web.Pages.ContractorTaxModel.Description.Length < 160, $"{Pay.Web.Pages.ContractorTaxModel.Description.Length} characters");
        Assert.True(Pay.Web.Pages.PtoModel.Description.Length < 160, $"{Pay.Web.Pages.PtoModel.Description.Length} characters");
    }

    [Fact]
    public void Planned_pages_stay_out_of_the_sitemap()
    {
        var paths = SiteCatalog.LivePaths(SiteCatalog.Calculators.Select(c => c with { IsLive = false }).ToList()).ToList();

        Assert.Equal(["/", "/methodology", "/sources", "/changelog", "/about", "/contact", "/privacy"], paths);
    }

    [Fact]
    public void A_live_page_joins_the_sitemap_once()
    {
        var texas = SiteCatalog.FindByUrl("/texas-paycheck-calculator")!;
        var calculators = SiteCatalog.Calculators.Select(c => c with { IsLive = c == texas }).ToList();

        var paths = SiteCatalog.LivePaths(calculators).ToList();

        Assert.Contains("/texas-paycheck-calculator", paths);
        Assert.DoesNotContain("/florida-paycheck-calculator", paths);
        Assert.Equal(paths.Count, paths.Distinct().Count());
    }
}
