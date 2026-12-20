using Tetris.Core.Engine;
using Tetris.Core.Model;
using Xunit;

namespace Tetris.Core.Tests;

/// <summary>
/// End-to-end verification of classic T-Spin setups from Huiji Wiki T-Spin Guide
/// (https://tetris.huijiwiki.com/wiki/T-Spin_指南) using real TetrisGame inputs,
/// SRS 90° kicks, SRS+ 180° kicks, 3-Corner detection, and scoring/attack rules.
/// </summary>
public sealed class TSpinWikiGuideTests
{
    private static void LoadBoardFromAscii(Board board, string[] rowsTopDown)
    {
        board.Clear();
        for (var i = 0; i < rowsTopDown.Length; i++)
        {
            var y = rowsTopDown.Length - 1 - i;
            var row = rowsTopDown[i];
            Assert.Equal(Board.Width, row.Length);
            for (var x = 0; x < Board.Width; x++)
            {
                if (row[x] == '#')
                {
                    board.SetCell(x, y, CellKind.Garbage);
                }
            }
        }
    }

    private static void SoftDropToY(TetrisGame game, int targetY)
    {
        while (game.Active.Y > targetY)
        {
            Assert.True(game.TrySoftDropStep(), $"Failed to soft drop from y={game.Active.Y} toward y={targetY}");
        }

        Assert.Equal(targetY, game.Active.Y);
    }

    [Fact]
    public void ClassicTSpinSingle_Awards2AttackAndFullTSpin()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "...#......", // y=2 overhang at (3,2)
            "###...####", // y=1 cleared by T
            "####.###..", // y=0 stays incomplete (cols 8,9 empty)
        ]);

        Assert.True(game.TryRotateCw()); // Spawn -> Right
        SoftDropToY(game, 1);
        Assert.True(game.TryRotateCw()); // Right -> Reverse at (4,1)
        game.HardDrop();

        Assert.Equal(1, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(2, game.LastClear.RawAttack);
        Assert.True(game.IsBackToBackActive);
    }

    [Fact]
    public void ClassicTSpinDouble_SymmetricLeftAndRightOverhangs()
    {
        // Left overhang + CW rotation (R -> 2)
        var leftGame = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(leftGame.Board,
        [
            "...#......", // y=2
            "###...####", // y=1
            "####.#####", // y=0
        ]);

        Assert.True(leftGame.TryRotateCw());
        SoftDropToY(leftGame, 1);
        Assert.True(leftGame.TryRotateCw());
        leftGame.HardDrop();

        Assert.Equal(2, leftGame.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, leftGame.LastClear.TSpin);
        Assert.Equal(4, leftGame.LastClear.RawAttack);

        // Right overhang + CCW rotation (L -> 2)
        var rightGame = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(rightGame.Board,
        [
            ".....#....", // y=2
            "###...####", // y=1
            "####.#####", // y=0
        ]);

        Assert.True(rightGame.TryRotateCcw());
        SoftDropToY(rightGame, 1);
        Assert.True(rightGame.TryRotateCcw());
        rightGame.HardDrop();

        Assert.Equal(2, rightGame.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, rightGame.LastClear.TSpin);
        Assert.Equal(4, rightGame.LastClear.RawAttack);
    }

    [Fact]
    public void TSpinMiniSingle_WallKickWithOneFrontCorner()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "#.........", // y=2 single front corner (0,2)
            "...#######", // y=1 cleared by Spawn T at (1,1)
            "#.######..", // y=0 incomplete (cols 8,9 empty)
        ]);

        Assert.True(game.TryRotateCw()); // Spawn -> Right at (4,20)
        Assert.True(game.TryMoveHorizontal(-3)); // x=1
        SoftDropToY(game, 1);
        Assert.True(game.TryRotateCcw()); // Right -> Spawn at (1,1), kickIndex=0 -> Mini T-Spin Single
        game.HardDrop();

        Assert.Equal(1, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Mini, game.LastClear.TSpin);
        Assert.Equal(0, game.LastClear.RawAttack);
        Assert.True(game.IsBackToBackActive);
    }

    [Fact]
    public void TSpinTriple_UsesFifthKickDownTwoAndAwards6Attack()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "..#.......", // y=4 overhang blocks 0->R Test 1 & Test 2
            "..........", // y=3
            "##.#######", // y=2
            "##..######", // y=1
            "##.#######", // y=0
        ]);

        // Spawn T at (4,20), drop straight to (4,3), slide left to (3,3), rotate CW -> 5th kick (-1,-2) to (2,1)
        SoftDropToY(game, 3);
        Assert.True(game.TryMoveHorizontal(-1)); // x=3, y=3
        Assert.True(game.TryRotateCw()); // 0 -> R Test 4: (-1,-2) -> Right at (2,1)
        Assert.Equal(2, game.Active.X);
        Assert.Equal(1, game.Active.Y);
        Assert.Equal(RotationState.Right, game.Active.Rotation);
        game.HardDrop();

        Assert.Equal(3, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(6, game.LastClear.RawAttack);
        Assert.True(game.IsBackToBackActive);
    }

    [Fact]
    public void IsoTSpinDouble_KickDownTwoWithBothFrontCorners()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "..##......", // y=4 blocks 2->R Test 0, Test 1, Test 2
            "..........", // y=3
            "....#.....", // y=2 front corner (4,2)
            "###..#####", // y=1
            "###.######", // y=0 front corner (4,0) + back corner (2,0)
        ]);

        Assert.True(game.TryRotateCw()); // Spawn -> Right (fits past overhang at x=2,3)
        Assert.True(game.TryMoveHorizontal(-4)); // x=0
        SoftDropToY(game, 3);
        Assert.True(game.TryMoveHorizontal(1)); // x=1, y=3
        Assert.True(game.TryRotateCw()); // Right -> Reverse at (1,3) (Wait: R->2 Test 0 at (1,3)!)
        Assert.True(game.TryMoveHorizontal(2)); // slide right to (3,3) under overhang
        Assert.True(game.TryRotateCcw()); // 2 -> R Test 3 (0,-2) -> Right at (3,1)
        Assert.Equal(3, game.Active.X);
        Assert.Equal(1, game.Active.Y);
        game.HardDrop();

        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(4, game.LastClear.RawAttack);
    }

    [Fact]
    public void NeoTSpinDouble_KickDownTwoWithOneFrontCornerIsMini()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "..##......", // y=4 blocks 2->R Test 0, Test 1, Test 2
            "..........", // y=3
            "..#.......", // y=2 back corner (2,2), front corner (4,2) is EMPTY
            "###..#####", // y=1
            "###.######", // y=0 back corner (2,0), single front corner (4,0)
        ]);

        Assert.True(game.TryRotate180()); // Spawn -> Reverse at (4,20)
        Assert.True(game.TryMoveHorizontal(1)); // x=5 clears overhang at x=2,3
        SoftDropToY(game, 3);
        Assert.True(game.TryMoveHorizontal(-2)); // slide left from (5,3) to (3,3)
        Assert.True(game.TryRotateCcw()); // 2 -> R Test 3 (0,-2) -> Right at (3,1), only 1 front corner -> Mini TSD
        Assert.Equal(3, game.Active.X);
        Assert.Equal(1, game.Active.Y);
        game.HardDrop();

        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Mini, game.LastClear.TSpin);
        Assert.Equal(1, game.LastClear.RawAttack);
    }

    [Fact]
    public void FinTSpinDouble_FifthKickPromotesOneFrontCornerToFullTSD()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "..##......", // y=4 blocks 2->R Test 0, Test 1, Test 2
            "..........", // y=3
            ".#........", // y=2 back corner (1,2), front corner (3,2) is EMPTY
            "##..######", // y=1
            "##.#######", // y=0 blocks Test 3 at (3,1); back (1,0) + single front (3,0)
        ]);

        Assert.True(game.TryRotate180()); // Spawn -> Reverse at (4,20)
        Assert.True(game.TryMoveHorizontal(1)); // x=5 clears overhang at x=2,3
        SoftDropToY(game, 3);
        Assert.True(game.TryMoveHorizontal(-2)); // slide left to (3,3)
        Assert.True(game.TryRotateCcw()); // 2 -> R Test 4 (-1,-2) -> Right at (2,1), promoted to Full TSD!
        Assert.Equal(2, game.Active.X);
        Assert.Equal(1, game.Active.Y);
        game.HardDrop();

        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(4, game.LastClear.RawAttack);
    }

    [Fact]
    public void FractalStackedTSpinDouble_ConsecutiveTwoTSDsTriggerB2BAndCombo()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "...#......", // y=4 overhang for T1, drops to y=2 as overhang for T2
            "###...####", // y=3
            "####.#####", // y=2
            "###...####", // y=1
            "####.#####", // y=0
        ]);

        // TSD #1 on rows 2..3
        Assert.True(game.TryRotateCw());
        SoftDropToY(game, 3);
        Assert.True(game.TryRotateCw());
        game.HardDrop();
        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(4, game.LastClear.RawAttack);
        Assert.False(game.LastClear.IsBackToBack);
        Assert.Equal(0, game.LastClear.Combo);

        // TSD #2 on rows 0..1 (immediate B2B + Combo 1 -> 4 + 1 B2B + 0 Combo = 5 attack)
        Assert.True(game.TryRotateCw());
        SoftDropToY(game, 1);
        Assert.True(game.TryRotateCw());
        game.HardDrop();
        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.True(game.LastClear.IsBackToBack);
        Assert.Equal(1, game.LastClear.Combo);
        Assert.Equal(5, game.LastClear.RawAttack);
    }

    [Fact]
    public void Rotate180_TSpinDouble_SucceedsWithSrsPlusKick()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        LoadBoardFromAscii(game.Board,
        [
            "...#......", // y=2 overhang at (3,2); corners (3,2), (3,0), (5,0) occupied
            "###...####", // y=1
            "####.#####", // y=0
        ]);

        // Enter pocket vertically as Right, align to Spawn, then flip 180° (0 -> 2) as the final move before lock
        Assert.True(game.TryRotateCw()); // Spawn -> Right at (4,20)
        SoftDropToY(game, 1); // clears (3,2)
        Assert.True(game.TryRotateCcw()); // Right -> Spawn at (4,1)
        Assert.True(game.TryRotate180()); // Spawn -> Reverse at (4,1) via SRS+ 180°
        Assert.Equal(4, game.Active.X);
        Assert.Equal(1, game.Active.Y);
        Assert.Equal(RotationState.Reverse, game.Active.Rotation);
        game.HardDrop();

        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(4, game.LastClear.RawAttack);
    }

    [Fact]
    public void FloorKickFloatsUpOneRow_ButLocksAtMax15Resets()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        SoftDropToY(game, 0);
        Assert.True(game.IsGrounded());

        // Official SRS floor kick: 0 -> R at floor uses Test 2 (-1, +1), raising anchor Y from 0 to 1.
        Assert.True(game.TryRotateCw());
        Assert.Equal(1, game.Active.Y);
        Assert.Equal(RotationState.Right, game.Active.Rotation);

        // Repeated rotations cannot keep T floating forever — lock reset limit forces lock.
        for (var i = 0; i < 40 && game.PiecesPlaced == 0; i++)
        {
            game.TryRotateCw();
            game.Tick(0.15);
        }

        Assert.True(game.PiecesPlaced >= 1);
    }
}
