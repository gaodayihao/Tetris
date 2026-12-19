using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class TSpinDetectorTests
{
    [Fact]
    public void DetectsFullTSpinWhenBothFrontCornersOccupied()
    {
        var board = new Board();
        // T facing Reverse (down) at (4, 1): front corners (3,0) & (5,0), back corner (3,2)
        board.SetCell(3, 0, CellKind.Garbage);
        board.SetCell(5, 0, CellKind.Garbage);
        board.SetCell(3, 2, CellKind.Garbage);

        var piece = new ActivePiece(PieceType.T, RotationState.Reverse, 4, 1);
        var kind = TSpinDetector.Detect(board, piece, lastMoveWasRotation: true, lastRotationWas90: true, lastKickIndex: 0);
        Assert.Equal(TSpinKind.Full, kind);
    }

    [Fact]
    public void DetectsMiniTSpinWhenOnlyOneFrontCornerOccupiedAndNotKick5()
    {
        var board = new Board();
        // T facing Right at (4, 1): front corners (5,2) & (5,0), back corners (3,2) & (3,0)
        board.SetCell(3, 2, CellKind.Garbage);
        board.SetCell(3, 0, CellKind.Garbage);
        board.SetCell(5, 0, CellKind.Garbage); // only 1 front corner

        var piece = new ActivePiece(PieceType.T, RotationState.Right, 4, 1);
        var kind = TSpinDetector.Detect(board, piece, lastMoveWasRotation: true, lastRotationWas90: true, lastKickIndex: 1);
        Assert.Equal(TSpinKind.Mini, kind);
    }

    [Fact]
    public void PromotesMiniToFullTSpinOnFifthSrsKick()
    {
        var board = new Board();
        board.SetCell(3, 2, CellKind.Garbage);
        board.SetCell(3, 0, CellKind.Garbage);
        board.SetCell(5, 0, CellKind.Garbage);

        var piece = new ActivePiece(PieceType.T, RotationState.Right, 4, 1);
        var kind = TSpinDetector.Detect(board, piece, lastMoveWasRotation: true, lastRotationWas90: true, lastKickIndex: 4);
        Assert.Equal(TSpinKind.Full, kind);
    }

    [Fact]
    public void DoesNotPromote180KickIndex4()
    {
        var board = new Board();
        board.SetCell(3, 2, CellKind.Garbage);
        board.SetCell(3, 0, CellKind.Garbage);
        board.SetCell(5, 0, CellKind.Garbage);

        var piece = new ActivePiece(PieceType.T, RotationState.Right, 4, 1);
        var kind = TSpinDetector.Detect(board, piece, lastMoveWasRotation: true, lastRotationWas90: false, lastKickIndex: 4);
        Assert.Equal(TSpinKind.Mini, kind);
    }

    [Fact]
    public void DoesNotDetectTSpinWithoutRotationOrForNonTPiece()
    {
        var board = new Board();
        board.SetCell(3, 0, CellKind.Garbage);
        board.SetCell(5, 0, CellKind.Garbage);
        board.SetCell(3, 2, CellKind.Garbage);

        var tPiece = new ActivePiece(PieceType.T, RotationState.Reverse, 4, 1);
        Assert.Equal(TSpinKind.None, TSpinDetector.Detect(board, tPiece, lastMoveWasRotation: false, true, 0));

        var jPiece = new ActivePiece(PieceType.J, RotationState.Reverse, 4, 1);
        Assert.Equal(TSpinKind.None, TSpinDetector.Detect(board, jPiece, lastMoveWasRotation: true, true, 0));
    }

    [Fact]
    public void EndToEndTSpinDoubleAwards4AttackAndScore()
    {
        var game = new TetrisGame(GameMode.Versus, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        // Build classic TSD cavity centered at x=4, rows 0..1 filled except T slot
        for (var x = 0; x < Board.Width; x++)
        {
            if (x != 4)
            {
                game.Board.SetCell(x, 0, CellKind.Garbage);
            }

            if (x < 3 || x > 5)
            {
                game.Board.SetCell(x, 1, CellKind.Garbage);
            }
        }
        // Overhang corner at (3,2) to trap T and trigger 3-corner T-Spin
        game.Board.SetCell(3, 2, CellKind.Garbage);

        // Rotate T to Right first so cols 4..5 clear the overhang at (3,2), then drop into the slot at y=1.
        Assert.True(game.TryRotateCw()); // Spawn -> Right at (4,20)
        while (game.Active.Y > 2)
        {
            Assert.True(game.TrySoftDropStep());
        }

        Assert.True(game.TrySoftDropStep()); // y=1: cells (4,2),(4,1),(4,0),(5,1)
        Assert.Equal(1, game.Active.Y);
        Assert.True(game.TryRotateCw()); // Right -> Reverse at (4,1), corners (3,0),(5,0),(3,2) occupied -> Full T-Spin Double!
        game.HardDrop();

        Assert.Equal(2, game.LastClear.LinesCleared);
        Assert.Equal(TSpinKind.Full, game.LastClear.TSpin);
        Assert.Equal(4, game.LastClear.RawAttack);
        Assert.Equal(4, game.LastClear.OutgoingAttack);
        Assert.Equal(1, game.TSpinCount);
        Assert.True(game.IsBackToBackActive);
    }
}
