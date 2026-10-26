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
    public static string Description(StateRules state, int year) => (state.Method, state.Programs.Count) switch
    {
        ("none", 0) => $"Free {year} {state.Name} paycheck calculator. {state.Name} has no state income tax: see federal tax, Social Security and Medicare on salary or hourly pay.",
        ("none", _) => $"Free {year} {state.Name} paycheck calculator: no state income tax, but {string.Join(" and ", state.Programs.Select(g => g.Name))} comes out. Salary or hourly.",
        _ => $"Free {year} {state.Name} paycheck calculator: take-home pay after federal and {state.Name} taxes, from salary or hourly pay.",
    };

    /// <summary>"401(k), HSA and health premiums through a cafeteria plan": the deductions a program leaves out of its wages.</summary>
    public static string ExcludedText(PayrollProgram program)
    {
        var names = new[] { ("k401", "401(k) contributions"), ("hsa", "HSA contributions"), ("section125", "health premiums through a cafeteria plan") }
            .Where(d => program.Excludes.Contains(d.Item1)).Select(d => d.Item2).ToList();
        return names.Count switch
        {
            0 => "",
            1 => names[0],
            _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
        };
    }
}
