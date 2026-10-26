using System.Globalization;

namespace Pay.Web.Site;

/// <summary>Number text shared by every page. Mirror of formatNumber in wwwroot/js/calc/paycheck-text.js.</summary>
public static class NumberText
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    /// <summary>
    /// Up to maxDecimals places, trailing zeros dropped, US grouping: 25, 33.33, 1,234.5. Halves round up by value as
    /// typed, not as stored in binary: 19.055 shows 19.06. Negatives get a true minus sign (−20), easier to see on a
    /// phone than a hyphen.
    /// </summary>
    public static string Format(double v, int maxDecimals)
    {
        var factor = Math.Pow(10, maxDecimals);
        var rounded = Math.Sign(v) * Math.Floor(Math.Abs(v) * factor * (1 + 1e-12) + 0.5) / factor;
        var text = Math.Abs(rounded).ToString("#,##0." + new string('#', maxDecimals), En);
        return rounded < 0 ? "−" + text : text;
    }

    /// <summary>Dollars and cents: $1,234.56, or −$12.30.</summary>
    public static string Money(double v)
    {
        var rounded = Math.Sign(v) * Math.Floor(Math.Abs(v) * 100 * (1 + 1e-12) + 0.5) / 100;
        var text = "$" + Math.Abs(rounded).ToString("#,##0.00", En);
        return rounded < 0 ? "−" + text : text;
    }

    /// <summary>Whole dollars, for thresholds: $184,500.</summary>
    public static string Dollars(double v) => "$" + Format(v, 0);

    /// <summary>A rate as a percent, up to two decimals: 0.062 → 6.2%.</summary>
    public static string Percent(double rate) => Format(rate * 100, 2) + "%";
}
