namespace Pay.Web.Site;

/// <summary>A group of pages on the home page (states, pay tools). Groups have no URL of their own.</summary>
public sealed record Group(string Slug, string Name, string Blurb);

/// <param name="IsLive">False until the page is built. Planned pages show as "coming soon" and are left out of the sitemap.</param>
/// <param name="StateCode">For a state page, the state's code in the tax data ("TX").</param>
public sealed record CalculatorPage(string GroupSlug, string Slug, string Name, string Summary, bool IsLive, string? StateCode = null)
{
    /// <summary>Flat URLs: /texas-paycheck-calculator, /overtime-calculator.</summary>
    public string Url => "/" + Slug;
}

/// <summary>
/// Every calculator on the site. Home, related links and the sitemap all read from here, so adding a page
/// means: build it, then flip IsLive to true. Slugs match the main search term and never change after launch.
/// </summary>
public static class SiteCatalog
{
    public const string SiteName = "SumTakeHome";
    public const string BaseUrl = "https://sumtakehome.com";
    public const string ContactEmail = "info@sumtakehome.com";

    public static readonly IReadOnlyList<Group> Groups =
    [
        new("states", "State paycheck calculators", "Take-home pay after federal, Social Security, Medicare, state and local taxes."),
        new("tools", "Pay tools", "Hourly and salary conversions, overtime, time cards, PTO and 1099 taxes."),
    ];

    public static readonly IReadOnlyList<CalculatorPage> Calculators =
    [
        // Phase 1: the nine states with no state income tax on wages (docs: Architecture & Tax-Data Model).
        new("states", "alaska-paycheck-calculator", "Alaska paycheck calculator", "Alaska take-home pay: no state income tax, with unemployment insurance.", IsLive: true, StateCode: "AK"),
        new("states", "florida-paycheck-calculator", "Florida paycheck calculator", "Florida take-home pay: no state income tax.", IsLive: true, StateCode: "FL"),
        new("states", "nevada-paycheck-calculator", "Nevada paycheck calculator", "Nevada take-home pay: no state income tax.", IsLive: true, StateCode: "NV"),
        new("states", "new-hampshire-paycheck-calculator", "New Hampshire paycheck calculator", "New Hampshire take-home pay: no state tax on wages.", IsLive: true, StateCode: "NH"),
        new("states", "south-dakota-paycheck-calculator", "South Dakota paycheck calculator", "South Dakota take-home pay: no state income tax.", IsLive: true, StateCode: "SD"),
        new("states", "tennessee-paycheck-calculator", "Tennessee paycheck calculator", "Tennessee take-home pay: no state income tax.", IsLive: true, StateCode: "TN"),
        new("states", "texas-paycheck-calculator", "Texas paycheck calculator", "Texas take-home pay: no state income tax.", IsLive: true, StateCode: "TX"),
        new("states", "washington-paycheck-calculator", "Washington paycheck calculator", "Washington take-home pay: no state income tax, with paid leave and WA Cares premiums.", IsLive: true, StateCode: "WA"),
        new("states", "wyoming-paycheck-calculator", "Wyoming paycheck calculator", "Wyoming take-home pay: no state income tax.", IsLive: true, StateCode: "WY"),

        new("tools", "salary-to-hourly-calculator", "Salary to hourly calculator", "Hourly rate from a yearly salary, and salary from an hourly rate.", IsLive: true),
        new("tools", "overtime-calculator", "Overtime calculator", "Overtime pay at time and a half or double time, by week.", IsLive: true),
        new("tools", "california-overtime-calculator", "California overtime calculator", "California daily overtime, double time and the seventh-day rule, by week.", IsLive: true),
        new("tools", "double-time-calculator", "Double time calculator", "Your double time rate, and pay for regular, time-and-a-half and double-time hours.", IsLive: true),
        new("tools", "alaska-overtime-calculator", "Alaska overtime calculator", "Alaska daily overtime after 8 hours and weekly overtime after 40, by week.", IsLive: true, StateCode: "AK"),
        new("tools", "nevada-overtime-calculator", "Nevada overtime calculator", "Nevada daily overtime for pay under 1.5 times minimum wage, and weekly overtime, by week.", IsLive: true, StateCode: "NV"),
        new("tools", "colorado-overtime-calculator", "Colorado overtime calculator", "Colorado overtime after 12 hours a day or 40 a week, by week.", IsLive: true, StateCode: "CO"),
        new("tools", "weighted-overtime-calculator", "Weighted overtime calculator", "Overtime on the weighted average when a week mixes pay rates or adds a bonus.", IsLive: true),
        new("tools", "no-tax-on-overtime-calculator", "No tax on overtime calculator", "The new federal overtime deduction: how much you can deduct and the tax it saves.", IsLive: true),
        new("tools", "time-card-calculator", "Time card calculator", "Hours worked from clock-in and clock-out times, with breaks.", IsLive: true),
        new("tools", "pto-calculator", "PTO calculator", "Paid time off accrued per paycheck and per year, in hours or days, and what your balance is worth.", IsLive: true),
        new("tools", "1099-tax-calculator", "1099 tax calculator", "Self-employment and income tax to set aside from 1099 pay.", IsLive: true),
    ];

    public static Group? FindGroup(string slug) => Groups.FirstOrDefault(g => g.Slug == slug);

    public static CalculatorPage? FindByUrl(string url) => Calculators.FirstOrDefault(c => c.Url == url);

    public static IEnumerable<CalculatorPage> InGroup(string groupSlug) => Calculators.Where(c => c.GroupSlug == groupSlug);

    /// <summary>Paths for sitemap.xml and the static export.</summary>
    public static IEnumerable<string> LivePaths() => LivePaths(Calculators);

    /// <summary>Same as <see cref="LivePaths()"/> for a given calculator list, so tests can flip pages live.</summary>
    public static IEnumerable<string> LivePaths(IReadOnlyList<CalculatorPage> calculators)
    {
        yield return "/";
        foreach (var calc in calculators.Where(c => c.IsLive)) yield return calc.Url;
        yield return "/methodology";
        yield return "/sources";
        yield return "/changelog";
        yield return "/about";
        yield return "/contact";
        yield return "/privacy";
    }
}
