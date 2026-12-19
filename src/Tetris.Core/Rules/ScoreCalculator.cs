using Tetris.Core.Model;

namespace Tetris.Core.Rules;

/// <summary>
/// Guideline scoring table matching docs/DESIGN.md §3.9.
/// </summary>
public static class ScoreCalculator
{
    public static bool IsBackToBackAction(int linesCleared, TSpinKind tSpin)
    {
        if (linesCleared <= 0)
        {
            return false;
        }

        return linesCleared == 4 || tSpin != TSpinKind.None;
    }

    public static int Calculate(
        int linesCleared,
        TSpinKind tSpin,
        bool isBackToBack,
        int combo,
        bool isPerfectClear,
        int level)
    {
        var basePoints = (tSpin, linesCleared) switch
        {
            (TSpinKind.Full, 0) => 400,
            (TSpinKind.Full, 1) => 800,
            (TSpinKind.Full, 2) => 1200,
            (TSpinKind.Full, 3) => 1600,
            (TSpinKind.Mini, 0) => 100,
            (TSpinKind.Mini, 1) => 200,
            (TSpinKind.Mini, 2) => 400,
            (TSpinKind.None, 1) => 100,
            (TSpinKind.None, 2) => 300,
            (TSpinKind.None, 3) => 500,
            (TSpinKind.None, 4) => 800,
            _ => 0,
        };

        if (isBackToBack && IsBackToBackAction(linesCleared, tSpin))
        {
            basePoints = (basePoints * 3) / 2;
        }

        var score = basePoints * level;

        if (linesCleared > 0 && combo >= 1)
        {
            score += 50 * combo * level;
        }

        if (isPerfectClear && linesCleared > 0)
        {
            var pcBonus = linesCleared switch
            {
                1 => 800,
                2 => 1200,
                3 => 1800,
                4 => isBackToBack ? 3200 : 2000,
                _ => 0,
            };
            score += pcBonus * level;
        }

        return score;
    }
}
