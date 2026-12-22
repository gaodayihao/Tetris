using Tetris.Core.Engine;
using Tetris.Core.Model;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class HoldAndPreviewTests
{
    [Fact]
    public void NextQueueAlwaysExposesFourPieces()
    {
        var game = new TetrisGame(GameMode.Marathon, 42u);
        Span<PieceType> preview = stackalloc PieceType[TetrisGame.NextPreviewCount];

        for (var turn = 0; turn < 20; turn++)
        {
            game.CopyNext(preview);
            for (var i = 0; i < TetrisGame.NextPreviewCount; i++)
            {
                Assert.True(Enum.IsDefined(preview[i]));
                Assert.Equal(preview[i], game.GetNext(i));
            }

            game.HardDrop();
        }
    }

    [Fact]
    public void HoldAllowsOnlyOneSwapPerTurnAndUnlocksAfterLock()
    {
        var gen = new FixedPieceGenerator(PieceType.T, PieceType.I, PieceType.L, PieceType.S, PieceType.Z);
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: gen);

        Assert.Equal(PieceType.T, game.Active.Type);
        Assert.Null(game.HoldPiece);
        Assert.False(game.HoldUsedThisTurn);

        // First hold stores T and spawns I
        Assert.True(game.TryHold());
        Assert.Equal(PieceType.T, game.HoldPiece);
        Assert.Equal(PieceType.I, game.Active.Type);
        Assert.True(game.HoldUsedThisTurn);

        // Second hold in the same cycle is rejected
        Assert.False(game.TryHold());
        Assert.Equal(PieceType.I, game.Active.Type);

        // Rotate and lock I -> Hold unlocks for next cycle
        game.TryRotateCw();
        game.HardDrop();
        Assert.False(game.HoldUsedThisTurn);
        Assert.Equal(PieceType.L, game.Active.Type);

        // Hold swaps L with T, resetting T to Spawn rotation
        Assert.True(game.TryHold());
        Assert.Equal(PieceType.T, game.Active.Type);
        Assert.Equal(RotationState.Spawn, game.Active.Rotation);
        Assert.Equal(PieceType.L, game.HoldPiece);
    }

    [Fact]
    public void SpawnPreviewDetectsBlockedNextPiece()
    {
        var gen = new FixedPieceGenerator(PieceType.I, PieceType.T);
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: gen);

        Assert.False(game.IsNextSpawnBlocked());
        // Block T's spawn position at (4, 20)
        game.Board.SetCell(4, 20, CellKind.Garbage);
        Assert.True(game.IsNextSpawnBlocked());
    }

    [Fact]
    public void HoldBlockOutFiresGameEndedEvent()
    {
        // Active O spawns at (4,20..5,21), leaving (3,20) free. Next is L, which uses (3,20).
        var gen = new FixedPieceGenerator(PieceType.O, PieceType.L);
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: gen);

        // Lock a cell at (3,20) — matches the scenario where a T cell sits at the edge of the spawn zone.
        game.Board.SetCell(3, 20, CellKind.T);

        var pieceLockedCount = 0;
        var endedReasons = new List<GameEndReason>();
        game.PieceLocked += _ => pieceLockedCount++;
        game.GameEnded += reason => endedReasons.Add(reason);

        Assert.True(game.TryHold());
        Assert.True(game.IsGameOver);
        Assert.Equal(GameEndReason.BlockOut, game.EndReason);
        Assert.Equal(0, pieceLockedCount);
        Assert.Equal([GameEndReason.BlockOut], endedReasons);
    }
}
