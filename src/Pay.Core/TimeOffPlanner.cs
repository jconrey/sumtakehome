using System.Globalization;
using System.Text.Json;

namespace Pay.Core;

/// <summary>
/// One holiday rule from holidays.json. Rule is "fixed" (Month, Day), "nthWeekday" (the Nth Weekday of Month; N -1 is
/// the last), "before" or "after" (the day before or after holiday Of's actual date), or "goodFriday" (two days
/// before Easter Sunday).
/// </summary>
public sealed record HolidayRule(string Key, string Name, string Rule, int Month, int Day, DayOfWeek Weekday, int N, string? Of);

/// <summary>A starting set of holidays the reader can then edit.</summary>
public sealed record HolidayPreset(string Key, string Name, IReadOnlyList<string> Holidays);

/// <summary>
/// The holidays section: the legal public holidays (5 U.S.C. 6103(a)), common employer holidays (not law), OPM's
/// weekend rule, quoted, and the presets.
/// </summary>
public sealed record HolidayRules(
    IReadOnlyList<HolidayRule> Federal,
    IReadOnlyList<HolidayRule> Employer,
    IReadOnlyList<HolidayPreset> Presets,
    string FederalSource,
    string WeekendSource,
    string SaturdayCite,
    string SundayCite)
{
    public IEnumerable<HolidayRule> All => Federal.Concat(Employer);

    public static HolidayRules From(JsonElement e)
    {
        static IReadOnlyList<HolidayRule> List(JsonElement group) => group.GetProperty("list").EnumerateArray()
            .Select(r => new HolidayRule(
                r.GetProperty("key").GetString()!,
                r.GetProperty("name").GetString()!,
                r.GetProperty("rule").GetString()!,
                r.TryGetProperty("month", out var m) ? m.GetInt32() : 0,
                r.TryGetProperty("day", out var d) ? d.GetInt32() : 0,
                r.TryGetProperty("weekday", out var w) ? Enum.Parse<DayOfWeek>(w.GetString()!) : DayOfWeek.Monday,
                r.TryGetProperty("n", out var n) ? n.GetInt32() : 0,
                r.TryGetProperty("of", out var of) ? of.GetString() : null))
            .ToList();
        var weekend = e.GetProperty("weekend");
        return new HolidayRules(
            List(e.GetProperty("federal")),
            List(e.GetProperty("employer")),
            e.GetProperty("presets").EnumerateArray()
                .Select(p => new HolidayPreset(p.GetProperty("key").GetString()!, p.GetProperty("name").GetString()!,
                    p.GetProperty("holidays").EnumerateArray().Select(h => h.GetString()!).ToList()))
                .ToList(),
            e.GetProperty("federal").GetProperty("source").GetString()!,
            weekend.GetProperty("source").GetString()!,
            weekend.GetProperty("saturdayCite").GetString()!,
            weekend.GetProperty("sundayCite").GetString()!);
    }
}

/// <summary>Holiday dates from the rules. Mirror: the date functions in src/Pay.Web/wwwroot/js/calc/pto-planner.js.</summary>
public static class HolidayCalendar
{
    /// <summary>The name custom dates get.</summary>
    public const string CustomName = "Your day off";

    /// <summary>The rule's actual date in a year, before any weekend move.</summary>
    public static DateOnly Date(HolidayRules rules, HolidayRule rule, int year) => rule.Rule switch
    {
        "fixed" => new DateOnly(year, rule.Month, rule.Day),
        "nthWeekday" => NthWeekday(year, rule.Month, rule.Weekday, rule.N),
        "before" => Date(rules, Find(rules, rule.Of), year).AddDays(-1),
        "after" => Date(rules, Find(rules, rule.Of), year).AddDays(1),
        "goodFriday" => Easter(year).AddDays(-2),
        _ => throw new InvalidOperationException($"Unknown holiday rule \"{rule.Rule}\" for {rule.Key}"),
    };

    private static HolidayRule Find(HolidayRules rules, string? key) =>
        rules.All.FirstOrDefault(r => r.Key == key) ?? throw new InvalidOperationException($"No holiday \"{key}\"");

    /// <summary>The nth weekday of a month; n -1 is the last.</summary>
    public static DateOnly NthWeekday(int year, int month, DayOfWeek weekday, int n)
    {
        if (n < 0)
        {
            var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
            return last.AddDays(-(((int)last.DayOfWeek - (int)weekday + 7) % 7));
        }
        var first = new DateOnly(year, month, 1);
        return first.AddDays(((int)weekday - (int)first.DayOfWeek + 7) % 7 + 7 * (n - 1));
    }

    /// <summary>Gregorian Easter Sunday (the anonymous Gregorian algorithm, Meeus/Jones/Butcher).</summary>
    public static DateOnly Easter(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451, month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }

    /// <summary>Saturday moves to Friday and Sunday to Monday (OPM).</summary>
    public static DateOnly Observed(DateOnly d) => d.DayOfWeek switch
    {
        DayOfWeek.Saturday => d.AddDays(-1),
        DayOfWeek.Sunday => d.AddDays(1),
        _ => d,
    };

    /// <summary>
    /// Every chosen holiday's date in years from..to, moved off weekends when <paramref name="move"/>, plus the custom
    /// dates (never moved). Holidays on one date share it, their names in rule order (federal, employer, custom).
    /// </summary>
    public static SortedDictionary<DateOnly, List<string>> Dates(HolidayRules rules, IReadOnlyCollection<string> keys,
        IEnumerable<DateOnly> custom, bool move, int from, int to)
    {
        var names = new SortedDictionary<DateOnly, List<string>>();
        void Add(DateOnly d, string name)
        {
            if (!names.TryGetValue(d, out var list)) names[d] = list = [];
            if (!list.Contains(name)) list.Add(name);
        }
        foreach (var rule in rules.All.Where(r => keys.Contains(r.Key)))
        {
            for (var y = from; y <= to; y++)
            {
                var d = Date(rules, rule, y);
                Add(move ? Observed(d) : d, rule.Name);
            }
        }
        foreach (var d in custom) Add(d, CustomName);
        return names;
    }
}

/// <param name="Start">The first of the 365 days planned (the page passes today).</param>
/// <param name="Holidays">Holiday keys from holidays.json.</param>
/// <param name="Custom">The reader's own days off; never moved.</param>
/// <param name="MoveWeekend">Move Saturday holidays to Friday and Sunday holidays to Monday.</param>
/// <param name="PerPaycheck">Hours of PTO each paycheck adds (from <see cref="PtoCalculator"/>).</param>
/// <param name="Frequency">How often the reader is paid.</param>
/// <param name="NextPayday">Weekly and biweekly: a payday on the schedule; null for the first Friday on or after Start.</param>
/// <param name="Balance">Hours in the balance on Start.</param>
/// <param name="Cap">The most the balance may hold, in hours; zero for no cap.</param>
/// <param name="HoursPerDay">Hours one PTO day uses; zero means no plan.</param>
/// <param name="Carryover">The most that carries past December 31, in hours; null for no limit.</param>
/// <param name="Reserve">Hours the plan must never dip below.</param>
public sealed record PlannerInput(
    DateOnly Start, IReadOnlyCollection<string> Holidays, IReadOnlyList<DateOnly> Custom, bool MoveWeekend,
    double PerPaycheck, PayFrequency Frequency, DateOnly? NextPayday, double Balance, double Cap, double HoursPerDay,
    double? Carryover, double Reserve);

public sealed record PlannedHoliday(DateOnly Date, string Name);

/// <summary>A run of days off. BalanceAfter (planned breaks only) is the balance after its last PTO day.</summary>
public sealed record TimeOffBreak(
    DateOnly Start, DateOnly End, int Days, int PtoDays, double PtoHours, IReadOnlyList<string> Holidays, double? BalanceAfter);

/// <summary>One day of the plan: Kind is "work", "weekend", "holiday" or "pto".</summary>
public sealed record PlanDay(DateOnly Date, string Kind, bool Payday);

public sealed record PlannerResult(
    DateOnly Start,
    DateOnly End,
    IReadOnlyList<PlannedHoliday> Holidays,
    int Paydays,
    int Candidates,
    IReadOnlyList<TimeOffBreak> Breaks,
    IReadOnlyList<TimeOffBreak> Ideas,
    int DaysOff,
    int PtoDays,
    double PtoHours,
    double Accrued,
    double LostToCap,
    double Forfeited,
    double EndBalance,
    IReadOnlyList<PlanDay> Days,
    IReadOnlyList<TraceStep> Trace);

/// <summary>
/// The PTO calculator's time-off planner: over the 365 days from Start, the breaks that string PTO days between
/// weekends and holidays, ranked by days off per PTO day, and the set the balance can pay for on each date as PTO
/// accrues each payday (stopping at the cap) and is cut to the carryover limit after December 31. Hours are never
/// rounded. The algorithm is spelled out in tools/test-vectors/pto_planner.py.
/// Mirror: src/Pay.Web/wwwroot/js/calc/pto-planner.js. Both are checked against data/test-vectors/pto-planner.json.
/// </summary>
public static class TimeOffPlanner
{
    public const int HorizonDays = 365;
    public const int MaxBreakDays = 16;
    public const int MaxPtoDays = 9;
    public const int MaxIdeas = 8;
    /// <summary>Allowance for binary rounding when comparing hours.</summary>
    private const double Epsilon = 1e-9;

    private sealed record Candidate(DateOnly Start, DateOnly End, int Days, int Pto, List<DateOnly> Work, int Rank);

    public static PlannerResult Calculate(PlannerInput input, HolidayRules rules)
    {
        var start = input.Start;
        var end = start.AddDays(HorizonDays - 1);
        var per = Units.NonNegative(input.PerPaycheck);
        var hpd = Units.NonNegative(input.HoursPerDay);
        var balance = Units.NonNegative(input.Balance);
        var cap = Units.NonNegative(input.Cap);
        double? carry = input.Carryover is { } c ? Units.NonNegative(c) : null;
        var reserve = Units.NonNegative(input.Reserve);

        var names = HolidayCalendar.Dates(rules, input.Holidays, input.Custom, input.MoveWeekend, start.Year - 1, end.Year + 1);
        string Kind(DateOnly d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "weekend"
            : names.ContainsKey(d) ? "holiday" : "work";
        string Name(DateOnly d) => string.Join(" and ", names[d]);

        var holidays = names.Keys.Where(d => d >= start && d <= end).Select(d => new PlannedHoliday(d, Name(d))).ToList();
        var paydays = Paydays(start, end, input.Frequency, input.NextPayday);

        // Every break: bounded by workdays, up to 16 days, holding a holiday and 1 to 9 PTO days.
        var found = new List<Candidate>();
        if (hpd > 0)
        {
            for (var s = start; s <= end; s = s.AddDays(1))
            {
                if (Kind(s.AddDays(-1)) != "work") continue;
                for (var length = 1; length <= MaxBreakDays; length++)
                {
                    var e = s.AddDays(length - 1);
                    if (e > end) break;
                    if (Kind(e.AddDays(1)) != "work") continue;
                    var work = new List<DateOnly>();
                    var holiday = false;
                    for (var d = s; d <= e; d = d.AddDays(1))
                    {
                        var k = Kind(d);
                        if (k == "work") work.Add(d);
                        else if (k == "holiday") holiday = true;
                    }
                    if (holiday && work.Count is >= 1 and <= MaxPtoDays) found.Add(new(s, e, length, work.Count, work, 0));
                }
            }
        }
        found.Sort(ByRank);
        var candidates = found.Select((x, i) => x with { Rank = i }).ToList();

        Ledger Run(IEnumerable<Candidate> chosen) =>
            RunLedger(start, end, chosen.SelectMany(x => x.Work).ToHashSet(), paydays, balance, per, cap, hpd, carry, reserve);

        // Greedy: the most days per PTO day first; a longer break may replace the breaks it contains.
        var plan = new List<Candidate>();
        while (true)
        {
            var eligible = new List<(int Days, int Pto, Candidate C, List<Candidate> Hit)>();
            foreach (var x in candidates)
            {
                if (plan.Contains(x)) continue;
                var hit = plan.Where(p => Overlaps(x, p)).ToList();
                if (hit.Any(p => p.Start < x.Start || p.End > x.End)) continue;
                var addDays = x.Days - hit.Sum(p => p.Days);
                var addPto = x.Pto - hit.Sum(p => p.Pto);
                if (addPto <= 0 || addDays <= addPto) continue;
                eligible.Add((addDays, addPto, x, hit));
            }
            eligible.Sort((a, b) =>
            {
                var byRatio = (b.Days * a.Pto).CompareTo(a.Days * b.Pto);
                return byRatio != 0 ? byRatio : a.C.Rank.CompareTo(b.C.Rank);
            });
            var took = false;
            foreach (var (_, _, x, hit) in eligible)
            {
                var trial = plan.Where(p => !hit.Contains(p)).Append(x).ToList();
                if (!Run(trial).Affordable) continue;
                plan = trial;
                took = true;
                break;
            }
            if (!took) break;
        }
        plan.Sort((a, b) => a.Start.CompareTo(b.Start));
        var ledger = Run(plan);

        var ideas = new List<Candidate>();
        foreach (var x in candidates)
        {
            if (ideas.Count == MaxIdeas) break;
            if (plan.Any(p => Overlaps(x, p)) || ideas.Any(p => Overlaps(x, p))) continue;
            ideas.Add(x);
        }

        List<string> HolidayNames(Candidate x)
        {
            var list = new List<string>();
            for (var d = x.Start; d <= x.End; d = d.AddDays(1))
                if (Kind(d) == "holiday") list.Add(Name(d));
            return list;
        }

        var breaks = plan.Select(x => new TimeOffBreak(x.Start, x.End, x.Days, x.Pto, x.Pto * hpd, HolidayNames(x),
            ledger.After[x.Work[^1]])).ToList();
        var ideaBreaks = ideas.Select(x => new TimeOffBreak(x.Start, x.End, x.Days, x.Pto, x.Pto * hpd, HolidayNames(x), null)).ToList();

        var pto = plan.SelectMany(x => x.Work).ToHashSet();
        var payset = paydays.ToHashSet();
        var days = new List<PlanDay>(HorizonDays);
        for (var d = start; d <= end; d = d.AddDays(1))
            days.Add(new PlanDay(d, pto.Contains(d) ? "pto" : Kind(d), payset.Contains(d)));

        List<TraceStep> trace =
        [
            new("plan.perPaycheck", per, null),
            new("plan.accrued", ledger.Accrued, null),
        ];
        if (ledger.Lost > Epsilon) trace.Add(new("plan.lostToCap", ledger.Lost, null));
        trace.Add(new("plan.used", ledger.Used, null));
        if (carry is not null) trace.Add(new("plan.forfeited", ledger.Forfeited, null));
        trace.Add(new("plan.endBalance", ledger.End, null));

        return new PlannerResult(start, end, holidays, paydays.Count, candidates.Count, breaks, ideaBreaks,
            plan.Sum(x => x.Days), plan.Sum(x => x.Pto), ledger.Used, ledger.Accrued, ledger.Lost, ledger.Forfeited,
            ledger.End, days, trace);
    }

    /// <summary>Most days per PTO day, then most days, then earliest.</summary>
    private static int ByRank(Candidate a, Candidate b)
    {
        var byRatio = (b.Days * a.Pto).CompareTo(a.Days * b.Pto);
        if (byRatio != 0) return byRatio;
        var byDays = b.Days.CompareTo(a.Days);
        return byDays != 0 ? byDays : a.Start.CompareTo(b.Start);
    }

    private static bool Overlaps(Candidate a, Candidate b) => a.Start <= b.End && b.Start <= a.End;

    /// <summary>
    /// Paydays from start to end: semimonthly the 15th and the last day of the month, monthly the last day; weekly
    /// and biweekly every 7 or 14 days on the schedule through <paramref name="next"/> (or the first Friday on or
    /// after start), from the first such day on or after start.
    /// </summary>
    public static List<DateOnly> Paydays(DateOnly start, DateOnly end, PayFrequency frequency, DateOnly? next)
    {
        var list = new List<DateOnly>();
        if (frequency is PayFrequency.Semimonthly or PayFrequency.Monthly)
        {
            for (var month = new DateOnly(start.Year, start.Month, 1); month <= end; month = month.AddMonths(1))
            {
                var last = new DateOnly(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
                DateOnly[] dates = frequency == PayFrequency.Semimonthly ? [new DateOnly(month.Year, month.Month, 15), last] : [last];
                list.AddRange(dates.Where(d => d >= start && d <= end));
            }
            return list;
        }
        var step = frequency == PayFrequency.Biweekly ? 14 : 7;
        var p = next ?? start.AddDays(((int)DayOfWeek.Friday - (int)start.DayOfWeek + 7) % 7);
        var offset = ((p.DayNumber - start.DayNumber) % step + step) % step;
        for (var d = start.AddDays(offset); d <= end; d = d.AddDays(step)) list.Add(d);
        return list;
    }

    private sealed record Ledger(bool Affordable, double Accrued, double Lost, double Used, double Forfeited, double End,
        Dictionary<DateOnly, double> After);

    /// <summary>Day by day: paydays add PTO up to the cap, PTO days take a workday's hours, December 31 cuts to the carryover.</summary>
    private static Ledger RunLedger(DateOnly start, DateOnly end, HashSet<DateOnly> pto, List<DateOnly> paydays,
        double balance, double per, double cap, double hpd, double? carry, double reserve)
    {
        var pays = paydays.ToHashSet();
        double bal = balance, accrued = 0, lost = 0, used = 0, forfeited = 0;
        var after = new Dictionary<DateOnly, double>();
        var affordable = true;
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            if (pays.Contains(d))
            {
                var add = cap == 0 ? per : Math.Max(0, Math.Min(per, cap - bal));
                bal += add;
                accrued += add;
                lost += per - add;
            }
            if (pto.Contains(d))
            {
                bal -= hpd;
                used += hpd;
                after[d] = bal;
                if (bal < reserve - Epsilon) affordable = false;
            }
            if (d is { Month: 12, Day: 31 } && carry is { } limit && bal > limit)
            {
                forfeited += bal - limit;
                bal = limit;
            }
        }
        return new Ledger(affordable, accrued, lost, used, forfeited, bal, after);
    }

    /// <summary>"2026-11-20" → the date; blank or anything else → null.</summary>
    public static DateOnly? ParseDate(string? s) =>
        s is { Length: 10 } && DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
