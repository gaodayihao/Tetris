using Tetris.Core.Engine;
using Tetris.Core.Model;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class LockDelayAndTopOutTests
{
    [Fact]
    public void PieceLocksAfterGravityCycleAtLevel1()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        while (game.Active.Y > 0)
        {
            game.TrySoftDropStep();
        }

        Assert.True(game.IsGrounded());
        // At Level 1, gravity cycle is 1.0s; grounded piece must NOT prematurely lock at 0.55s.
        game.Tick(0.55);
        Assert.Equal(0, game.PiecesPlaced);

        game.Tick(0.50);
        Assert.Equal(1, game.PiecesPlaced);
    }

    [Fact]
    public void PieceKeepsHalfSecondMinimumLockDelayAtHighLevel()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.I));
        // Clear 40 lines to reach Level 5 where gravity cycle < 0.5s.
        for (var wave = 0; wave < 10; wave++)
        {
            for (var r = 0; r < 4; r++)
            {
                for (var x = 0; x < Board.Width; x++)
                {
                    if (x < 3 || x > 6)
                    {
                        game.Board.SetCell(x, r, CellKind.Garbage);
                    }
                }
            }

            for (var i = 0; i < 4; i++)
            {
                game.HardDrop();
            }
        }

        Assert.True(game.Level >= 5);
        while (game.TrySoftDropStep())
        {
        }

        Assert.True(game.IsGrounded());
        game.Tick(0.4);
        Assert.Equal(40, game.PiecesPlaced);

        game.Tick(0.15);
        Assert.Equal(41, game.PiecesPlaced);
    }

    [Fact]
    public void LockResetLimitForcesLockAtFifteenResets()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        while (game.Active.Y > 0)
        {
            game.TrySoftDropStep();
        }

        Assert.True(game.IsGrounded());
        var dx = 1;
        for (var i = 0; i < TetrisGame.MaxLockResets - 1; i++)
        {
            Assert.True(game.TryMoveHorizontal(dx));
            dx = -dx;
            Assert.Equal(0, game.PiecesPlaced);
        }

        // 15th reset triggers immediate lock while grounded
        game.TryMoveHorizontal(dx);
        Assert.Equal(1, game.PiecesPlaced);
    }

    [Fact]
    public void BlockOutTriggersWhenSpawnOverlapsExistingCells()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));

        // Move active T away first, place a blocker at the next piece's spawn cell (4, 20), then lock active T.
        Assert.True(game.TryMoveHorizontal(-3));
        game.Board.SetCell(4, 20, CellKind.Garbage);
        game.HardDrop();
        Assert.True(game.IsGameOver);
        Assert.Equal(GameEndReason.BlockOut, game.EndReason);
    }

    [Fact]
    public void LockOutTriggersWhenPieceLocksEntirelyAboveVisibleBoard()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        // Support platform at row 19 so O locks at y=20..21
        for (var x = 0; x < 6; x++)
        {
            game.Board.SetCell(x, 19, CellKind.Garbage);
        }

        game.HardDrop();
        Assert.True(game.IsGameOver);
        Assert.Equal(GameEndReason.LockOut, game.EndReason);
    }

    [Fact]
    public void Sprint40LCompletesAt40LinesAndKeepsLevel1()
    {
        var game = new TetrisGame(GameMode.Sprint40L, 1u, customGenerator: new FixedPieceGenerator(PieceType.I));
        for (var wave = 0; wave < 10; wave++)
        {
            // Fill rows 0..3 cols 0..5 & 7..9? Wait, easier: fill rows 0..3 cols 0..2 & 7..9, drop I horizontally? No, I width=4.
            // Fill rows 0..3 cols 0..5 & 6..9 minus col 3..6 = 4 rows * 6 cols filled, then drop I horizontal? Wait I covers 4 cols in 1 row!
            // So do 40 single-line clears cleanly with horizontal I at cols 3..6!
            for (var r = 0; r < 4; r++)
            {
                for (var x = 0; x < Board.Width; x++)
                {
                    if (x < 3 || x > 6)
                    {
                        game.Board.SetCell(x, r, CellKind.Garbage);
                    }
                }
            }

            for (var i = 0; i < 4; i++)
            {
                game.HardDrop();
            }
        }

        Assert.True(game.IsGameOver);
        Assert.Equal(GameEndReason.SprintCompleted, game.EndReason);
        Assert.Equal(40, game.LinesCleared);
        Assert.Equal(1, game.Level);
    }

    [Fact]
    public void SoftDropAfterWaitingDoesNotTeleportToBottom()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        var startY = game.Active.Y;

        // Wait 0.85s at Level 1 (1.0s/row): piece has not yet dropped a row.
        game.Tick(0.85, softDropHeld: false);
        Assert.Equal(startY, game.Active.Y);

        // Press/hold soft drop for a single 16ms frame (20x SDF): must NOT burn the 0.85s as 17 rows.
        game.Tick(0.016, softDropHeld: true, softDropFactor: 20.0);
        var dropped = startY - game.Active.Y;
        Assert.InRange(dropped, 0, 1);
    }

    [Fact]
    public void LockInducedGameOverFiresPieceLockedBeforeGameEnded()
    {
        // Case 1: BlockOut after lock
        var blockOutGame = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        var blockOutEvents = new List<string>();
        blockOutGame.PieceLocked += _ => blockOutEvents.Add("PieceLocked");
        blockOutGame.GameEnded += reason => blockOutEvents.Add($"GameEnded:{reason}");

        Assert.True(blockOutGame.TryMoveHorizontal(-3));
        blockOutGame.Board.SetCell(4, 20, CellKind.Garbage);
        blockOutGame.HardDrop();

        Assert.True(blockOutGame.IsGameOver);
        Assert.Equal(GameEndReason.BlockOut, blockOutGame.EndReason);
        Assert.Equal(["PieceLocked", "GameEnded:BlockOut"], blockOutEvents);

        // Case 2: LockOut
        var lockOutGame = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        var lockOutEvents = new List<string>();
        lockOutGame.PieceLocked += _ => lockOutEvents.Add("PieceLocked");
        lockOutGame.GameEnded += reason => lockOutEvents.Add($"GameEnded:{reason}");

        for (var x = 0; x < 6; x++)
        {
            lockOutGame.Board.SetCell(x, 19, CellKind.Garbage);
        }

        lockOutGame.HardDrop();

        Assert.True(lockOutGame.IsGameOver);
        Assert.Equal(GameEndReason.LockOut, lockOutGame.EndReason);
        Assert.Equal(["PieceLocked", "GameEnded:LockOut"], lockOutEvents);
    }
}
