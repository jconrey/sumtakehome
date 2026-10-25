namespace Pay.Core;

/// <summary>Input cleanup shared by every calculator. Mirror: the same guard at the top of each JS compute function.</summary>
public static class Units
{
    /// <summary>Negative or non-finite user input is treated as zero rather than throwing.</summary>
    public static double NonNegative(double value) => double.IsFinite(value) && value > 0 ? value : 0;
}
