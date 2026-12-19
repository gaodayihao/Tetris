using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class AttackAndGarbageTests
{
    [Theory]
    [InlineData(1, TSpinKind.None, false, 0, false, 0)]
    [InlineData(2, TSpinKind.None, false, 0, false, 1)]
    [InlineData(3, TSpinKind.None, false, 0, false, 2)]
    [InlineData(4, TSpinKind.None, false, 0, false, 4)]
    [InlineData(4, TSpinKind.None, true, 0, false, 5)]
    [InlineData(1, TSpinKind.Mini, false, 0, false, 0)]
    [InlineData(2, TSpinKind.Mini, false, 0, false, 1)]
    [InlineData(2, TSpinKind.Mini, true, 0, false, 2)]
    [InlineData(1, TSpinKind.Full, false, 0, false, 2)]
    [InlineData(2, TSpinKind.Full, false, 0, false, 4)]
    [InlineData(3, TSpinKind.Full, false, 0, false, 6)]
    [InlineData(3, TSpinKind.Full, true, 0, false, 7)]
    [InlineData(1, TSpinKind.None, false, 0, true, 10)]
    [InlineData(4, TSpinKind.None, true, 11, true, 10)] // 4 + 1 + 5 = 10
    [InlineData(3, TSpinKind.Full, true, 11, true, 12)] // 6 + 1 + 5 = 12 >= 10
    public void AttackCalculatorMatchesGuidelineTable(
        int lines, TSpinKind tSpin, bool b2b, int combo, bool pc, int expected)
    {
        Assert.Equal(expected, AttackCalculator.Calculate(lines, tSpin, b2b, combo, pc));
    }

    [Fact]
    public void GarbageQueueCountersFifoAndReturnsExcess()
    {
        var q = new GarbageQueue();
        q.Enqueue(3, 2);
        q.Enqueue(4, 7);
        Assert.Equal(7, q.TotalLines);

        var (cancelled1, rem1) = q.Cancel(5);
        Assert.Equal(5, cancelled1);
        Assert.Equal(0, rem1);
        Assert.Equal(2, q.TotalLines);
        Assert.Equal(new GarbageBatch(2, 7), q.Batches[0]);

        var (cancelled2, rem2) = q.Cancel(6);
        Assert.Equal(2, cancelled2);
        Assert.Equal(4, rem2);
        Assert.Equal(0, q.TotalLines);
        Assert.Empty(q.Batches);
    }

    [Fact]
    public void GarbageRisesAtMostEightLinesPerNonClearingLockWithSharedHolePerBatch()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        game.ReceiveGarbage(6, 2);
        game.ReceiveGarbage(5, 8);
        Assert.Equal(11, game.Garbage.TotalLines);

        // Lock without clearing lines -> rises 8 rows (6 with hole 2, then 2 with hole 8); 3 remain queued
        game.HardDrop();
        Assert.Equal(8, game.LastClear.RisenGarbage);
        Assert.Equal(3, game.Garbage.TotalLines);

        // Verify bottom 2 rows (most recently pushed) have hole at 8, and rows 2..7 have hole at 2
        for (var y = 0; y < 2; y++)
        {
            Assert.Equal(CellKind.Empty, game.Board.GetCell(8, y));
            Assert.Equal(CellKind.Garbage, game.Board.GetCell(2, y));
        }

        for (var y = 2; y < 8; y++)
        {
            Assert.Equal(CellKind.Empty, game.Board.GetCell(2, y));
            Assert.Equal(CellKind.Garbage, game.Board.GetCell(8, y));
        }

        // Next non-clearing lock rises remaining 3
        game.HardDrop();
        Assert.Equal(3, game.LastClear.RisenGarbage);
        Assert.Equal(0, game.Garbage.TotalLines);
    }

    [Fact]
    public void GarbageDoesNotRiseOnLineClearingLockAndCanBeCancelled()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.I));
        game.ReceiveGarbage(3, 4);

        // Fill rows 0..3 except col 5 (vertical I clears 4 lines -> Tetris = 4 attack -> cancels 3, sends 1)
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < Board.Width; x++)
            {
                if (x != 5)
                {
                    game.Board.SetCell(x, y, CellKind.Garbage);
                }
            }
        }
        // Keep one leftover block above row 3 so this clear is a normal Tetris (4 attack) rather than a PC (10 attack).
        game.Board.SetCell(0, 4, CellKind.Garbage);

        game.TryRotateCw(); // Right puts vertical I at col 5
        game.HardDrop();

        Assert.Equal(4, game.LastClear.LinesCleared);
        Assert.Equal(0, game.LastClear.RisenGarbage);
        Assert.Equal(3, game.LastClear.CancelledGarbage);
        Assert.Equal(1, game.LastClear.OutgoingAttack);
        Assert.InRange(game.LastClear.OutgoingHoleColumn, 0, Board.Width - 1);
        Assert.Equal(0, game.Garbage.TotalLines);
    }

    [Fact]
    public void GarbageOverflowTriggersGameOver()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        game.Board.SetCell(0, Board.TotalHeight - 1, CellKind.Garbage);
        game.ReceiveGarbage(2, 5);

        game.HardDrop();
        Assert.True(game.IsGameOver);
        Assert.Equal(GameEndReason.GarbageOverflow, game.EndReason);
    }

    [Fact]
    public void EffectiveDangerRowClampsPendingGarbageToEight()
    {
        var game = new TetrisGame(GameMode.Versus, 1u);
        game.Board.SetCell(0, 10, CellKind.Garbage);
        game.ReceiveGarbage(12, 3);

        Assert.Equal(18, game.GetEffectiveDangerRow());
    }

    [Fact]
    public void ComboContinuesWithinTwoSecondWindow()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.I));
        FillRowExceptCenterI(game.Board, 0);
        game.HardDrop();
        Assert.Equal(0, game.Combo);

        game.Tick(1.5);
        Assert.Equal(0, game.Combo);
        Assert.True(game.ComboRemainingSeconds > 0.0);

        FillRowExceptCenterI(game.Board, 0);
        game.HardDrop();
        Assert.Equal(1, game.Combo);
    }

    [Fact]
    public void ComboExpiresAfterTwoSecondTimeout()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.I));
        FillRowExceptCenterI(game.Board, 0);
        game.HardDrop();
        Assert.Equal(0, game.Combo);

        game.Tick(2.1);
        Assert.Equal(-1, game.Combo);
        Assert.Equal(0.0, game.ComboRemainingSeconds);

        FillRowExceptCenterI(game.Board, 0);
        game.HardDrop();
        Assert.Equal(0, game.Combo);
    }

    [Fact]
    public void ComboNeverExpiresWhenTimeoutDisabled()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.I), comboTimeoutSeconds: 0.0);
        Assert.False(game.HasComboTimeLimit);

        FillRowExceptCenterI(game.Board, 0);
        game.HardDrop();
        Assert.Equal(0, game.Combo);

        game.Tick(10.0);
        Assert.Equal(0, game.Combo);
        Assert.Equal(0.0, game.ComboRemainingSeconds);

        FillRowExceptCenterI(game.Board, 0);
        game.HardDrop();
        Assert.Equal(1, game.Combo);
    }

    private static void FillRowExceptCenterI(Board board, int y)
    {
        for (var x = 0; x < Board.Width; x++)
        {
            if (x < 3 || x > 6)
            {
                board.SetCell(x, y, CellKind.Garbage);
            }
        }
    }
}
