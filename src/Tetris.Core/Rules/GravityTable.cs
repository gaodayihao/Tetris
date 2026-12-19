namespace Tetris.Core.Rules;

/// <summary>
/// Standard Guideline Marathon gravity formula matching docs/DESIGN.md §3.9.
/// </summary>
public static class GravityTable
{
    public const int MinLevel = 1;
    public const int MaxLevel = 15;

    public static double GetSecondsPerRow(int level)
    {
        var clamped = Math.Clamp(level, MinLevel, MaxLevel);
        var n = clamped - 1;
        return Math.Pow(0.8 - n * 0.007, n);
    }
}
