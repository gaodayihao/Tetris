using Tetris.Core.Model;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void CoreInfoExposesExpectedConstants()
    {
        Assert.Equal("Tetris.Core", CoreInfo.EngineName);
        Assert.Equal(1, CoreInfo.ProtocolVersion);
    }

    [Fact]
    public void ClearFullLines_SetsExactClearedRowMask()
    {
        var board = new Board();
        for (var x = 0; x < Board.Width; x++)
        {
            board.SetCell(x, 0, CellKind.Garbage);
            board.SetCell(x, 2, CellKind.T);
        }

        board.SetCell(3, 1, CellKind.I);

        var cleared = board.ClearFullLines(out var mask);

        Assert.Equal(2, cleared);
        Assert.Equal(0b101u, mask);
        Assert.Equal(CellKind.I, board.GetCell(3, 0));
    }
}
