using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>One day's entries as typed, for the form.</summary>
public sealed record TimeCardDayEntry(string? In, string? Out, string? Break);

/// <summary>
/// The time card calculator, /time-card-calculator: hours worked from clock-in and clock-out times less unpaid breaks,
/// for one or two workweeks, and the pay for them with federal overtime, from the query string so any result can be
/// shared as a link (?rate=20&amp;round=15&amp;weeks=1&amp;i2=09:00&amp;o2=17:30&amp;b2=30 ...). time-card-page.js builds the
/// same input in the browser. A link that names any field leaves the fields it doesn't name blank, the same as the
/// page script; with no fields at all the page shows a sample week.
/// </summary>
public class TimeCardModel(TaxTables tables, TraceLabels labels) : PageModel
{
    public const string PagePath = "/time-card-calculator";

    /// <summary>The most days the form holds: two workweeks.</summary>
    public const int MaxDays = 14;

    public TaxTables Tables => tables;
    public TraceLabels Labels => labels;
    public TimeCardRules Rules => tables.TimeCard;
    public CalculatorPage PageInfo { get; private set; } = null!;

    public string? Rate { get; private set; }
    public string? Round { get; private set; }
    public string? Weeks { get; private set; }
    public IReadOnlyList<TimeCardDayEntry> Days { get; private set; } = [];

    public TimeCardInput Input { get; private set; } = null!;
    public TimeCardResult Result { get; private set; } = null!;

    /// <summary>The hourly rate as the engine read it, for the wording.</summary>
    public double RateValue => Math.Max(0, Input.Rate);

    /// <summary>Every query-string field the page reads; the page script mirrors the same list.</summary>
    public static IEnumerable<string> FieldNames =>
        new[] { "rate", "round", "weeks" }.Concat(Enumerable.Range(1, MaxDays).SelectMany(n => new[] { $"i{n}", $"o{n}", $"b{n}" }));

    /// <summary>The sample week: Monday to Friday, 9:00 to 5:30 with a 30-minute lunch.</summary>
    private static readonly TimeCardDayEntry SampleDay = new("09:00", "17:30", "30");

    public IActionResult OnGet()
    {
        if (SiteCatalog.FindByUrl(PagePath) is not { IsLive: true } page) return NotFound();
        PageInfo = page;
        var q = Request.Query;
        if (FieldNames.Any(q.ContainsKey))
        {
            string? Get(string name) => q.TryGetValue(name, out var v) ? v.ToString() : null;
            Rate = Get("rate");
            Round = Get("round");
            Weeks = Get("weeks");
            Days = Enumerable.Range(1, MaxDays).Select(n => new TimeCardDayEntry(Get($"i{n}"), Get($"o{n}"), Get($"b{n}"))).ToList();
        }
        else
        {
            Days = Enumerable.Range(0, MaxDays).Select(i => i is >= 1 and <= 5 ? SampleDay : new TimeCardDayEntry(null, null, null)).ToList();
        }
        Input = ToInput(Rate, Round, Weeks, Days);
        Result = TimeCardCalculator.Calculate(Input, tables);
        return Page();
    }

    /// <summary>Another result for the page's own examples: days as (in, out, break minutes) from the first day of the workweek.</summary>
    public TimeCardResult Example(double rate, int round, params (string In, string Out, double Break)[] days) =>
        TimeCardCalculator.Calculate(new TimeCardInput(rate, round, days.Length > Rules.WorkweekDays ? 2 : 1,
            days.Select(d => new TimeCardDay(d.In, d.Out, d.Break)).ToList()), tables);

    /// <summary>The sources this page uses, in the order the page cites them.</summary>
    public static readonly string[] SourceKeys = ["cfr-785-19", "cfr-785-18", "cfr-785-48", "cfr-778-105", "cfr-778-104", "dol-overtime"];

    /// <summary>The newest date the figures this page uses were checked against their sources.</summary>
    public DateOnly LastUpdated => SourceKeys.Max(k => tables.Sources[k].Retrieved);

    /// <summary>The meta description, under 160 characters.</summary>
    public const string Description = "Free time card calculator: add clock-in and clock-out times with lunch breaks for a week or two. Hours:minutes, decimal hours and overtime pay.";

    private static TimeCardInput ToInput(string? rate, string? round, string? weeks, IReadOnlyList<TimeCardDayEntry> days) => new(
        Number(rate),
        int.TryParse(round, NumberStyles.None, CultureInfo.InvariantCulture, out var r) ? r : 0,
        weeks?.Trim() == "2" ? 2 : 1,
        days.Select(d => new TimeCardDay(d.In, d.Out, Number(d.Break))).ToList());

    private static double Number(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : 0;
}
