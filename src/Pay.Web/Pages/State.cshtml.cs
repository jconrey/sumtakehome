using Microsoft.AspNetCore.Mvc;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// One state's paycheck calculator, /{state}-paycheck-calculator: the national calculator plus that state's income tax,
/// with "how this state taxes your paycheck" generated from its data file. Not found unless the catalog has the page live
/// and the year's data has the state.
/// </summary>
public class StateModel(TaxTables tables, TraceLabels labels) : PaycheckPageModel(tables, labels)
{
    public CalculatorPage PageInfo { get; private set; } = null!;

    public IActionResult OnGet(string state)
    {
        if (SiteCatalog.FindByUrl($"/{state}-paycheck-calculator") is not { IsLive: true, StateCode: { } code } page
            || !Tables.States.TryGetValue(code, out var rules))
        {
            return NotFound();
        }
        PageInfo = page;
        Calculate(rules);
        return Page();
    }

    /// <summary>"Texas Paycheck Calculator 2026: take-home pay after taxes".</summary>
    public static string Title(StateRules state, int year) => $"{state.Name} Paycheck Calculator {year}: take-home pay after taxes";

    /// <summary>The meta description, under 160 characters for every state.</summary>
    public static string Description(StateRules state, int year) => state.Method == "none"
        ? $"Free {year} {state.Name} paycheck calculator. {state.Name} has no state income tax: see federal tax, Social Security and Medicare on salary or hourly pay."
        : $"Free {year} {state.Name} paycheck calculator: take-home pay after federal and {state.Name} taxes, from salary or hourly pay.";
}
