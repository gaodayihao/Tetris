using Tetris.Core.Model;

namespace Tetris.Core.Rules;

/// <summary>
/// Guideline versus attack table matching docs/DESIGN.md §4.1.
/// </summary>
public static class AttackCalculator
{
    private static readonly int[] ComboTable = [0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 4, 5];

    public static int Calculate(
        int linesCleared,
        TSpinKind tSpin,
        bool isBackToBack,
        int combo,
        bool isPerfectClear)
    {
        if (linesCleared <= 0)
        {
            return 0;
        }

        var attack = (tSpin, linesCleared) switch
        {
            (TSpinKind.None, 1) => 0,
            (TSpinKind.None, 2) => 1,
            (TSpinKind.None, 3) => 2,
            (TSpinKind.None, 4) => 4,
            (TSpinKind.Mini, 1) => 0,
            (TSpinKind.Mini, 2) => 1,
            (TSpinKind.Full, 1) => 2,
            (TSpinKind.Full, 2) => 4,
            (TSpinKind.Full, 3) => 6,
            _ => 0,
        };

        if (isBackToBack && ScoreCalculator.IsBackToBackAction(linesCleared, tSpin))
        {
            attack += 1;
        }

        if (combo > 0)
        {
            var idx = combo >= ComboTable.Length ? ComboTable.Length - 1 : combo;
            attack += ComboTable[idx];
        }

        if (isPerfectClear)
        {
            attack = Math.Max(10, attack);
        }

        return attack;
    }
}
