using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;
using Xunit;

namespace Tetris.Core.Tests;

internal sealed class FixedPieceGenerator(params PieceType[] pieces) : IPieceGenerator
{
    private int _index;

    public PieceType Next()
    {
        var piece = pieces[_index % pieces.Length];
        _index++;
        return piece;
    }
}

public sealed class SrsAnd180KickTests
{
    [Fact]
    public void TPieceKicksOffRightWallWhenRotatingLeftToReverse()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        Assert.True(game.TryRotateCcw()); // Spawn -> Left
        Assert.True(game.TryMoveHorizontal(5)); // Center at x=9 (vertical bar flush against right wall)
        Assert.Equal(9, game.Active.X);
        Assert.Equal(RotationState.Left, game.Active.Rotation);
        Assert.False(game.TryMoveHorizontal(1));

        // Rotating Left -> Reverse needs SRS kick (-1, 0) to stay within bounds (0..9)
        Assert.True(game.TryRotateCcw());
        Assert.Equal(RotationState.Reverse, game.Active.Rotation);
        Assert.Equal(8, game.Active.X);

        // Verify JLSTZ L->0 kick table values directly
        var kicks = SrsWallKicks.GetKicks(PieceType.T, RotationState.Left, RotationState.Spawn);
        Assert.Equal(new Int2(0, 0), kicks[0]);
        Assert.Equal(new Int2(-1, 0), kicks[1]);
        Assert.Equal(new Int2(-1, -1), kicks[2]);
        Assert.Equal(new Int2(0, 2), kicks[3]);
        Assert.Equal(new Int2(-1, 2), kicks[4]);
    }

    [Fact]
    public void IPieceUsesStandardSrsWallKickNearRightWall()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.I));
        // Move I to right edge (cols 6..9) and rotate CW
        Assert.True(game.TryMoveHorizontal(3));
        Assert.Equal(6, game.Active.X);
        Assert.True(game.TryRotateCw());
        Assert.Equal(RotationState.Right, game.Active.Rotation);

        // Move vertical I flush against x=9 (Right col offset = 2, so X=7)
        Assert.True(game.TryMoveHorizontal(1));
        Assert.Equal(7, game.Active.X);
        // Rotating R->2 needs horizontal kick left (-1, 0) to stay inside 0..9
        Assert.True(game.TryRotateCw());
        Assert.Equal(RotationState.Reverse, game.Active.Rotation);
        Assert.Equal(6, game.Active.X);
    }

    [Fact]
    public void TPiece180KickJumpsUpWhenFloorBlocksBaseRotation()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.T));
        // Drop T straight to floor (y=0, Spawn nose points up)
        for (var i = 0; i < 20; i++)
        {
            game.TrySoftDropStep();
        }

        Assert.Equal(0, game.Active.Y);
        Assert.Equal(RotationState.Spawn, game.Active.Rotation);

        // 0 -> 2 at y=0 would push nose to y=-1 (out of bounds), SRS+ 180 kick (0,+1) lifts it to y=1!
        Assert.True(game.TryRotate180());
        Assert.Equal(RotationState.Reverse, game.Active.Rotation);
        Assert.Equal(1, game.Active.Y);
    }

    [Fact]
    public void OPieceRotationDoesNotShiftPosition()
    {
        var game = new TetrisGame(GameMode.Marathon, 1u, customGenerator: new FixedPieceGenerator(PieceType.O));
        var before = game.Active;
        Assert.True(game.TryRotateCw());
        Assert.Equal(before.X, game.Active.X);
        Assert.Equal(before.Y, game.Active.Y);
        Assert.True(game.TryRotate180());
        Assert.Equal(before.X, game.Active.X);
        Assert.Equal(before.Y, game.Active.Y);
    }
}
