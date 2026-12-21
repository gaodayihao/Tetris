using Tetris.Core.Rules;

namespace Tetris.Core.Model;

public sealed class Board
{
    public const int Width = 10;
    public const int VisibleHeight = 20;
    public const int TotalHeight = 40;
    public const int SnapshotRows = 22;
    public const int GridNibblesLength = 110;

    private readonly CellKind[] _cells = new CellKind[Width * TotalHeight];

    public CellKind GetCell(int x, int y)
    {
        if (!IsInBounds(x, y))
        {
            throw new ArgumentOutOfRangeException($"({x}, {y}) is out of board bounds.");
        }

        return _cells[y * Width + x];
    }

    public void SetCell(int x, int y, CellKind kind)
    {
        if (!IsInBounds(x, y))
        {
            throw new ArgumentOutOfRangeException($"({x}, {y}) is out of board bounds.");
        }

        _cells[y * Width + x] = kind;
    }

    public void Clear() => Array.Clear(_cells);

    public static bool IsInBounds(int x, int y) =>
        x >= 0 && x < Width && y >= 0 && y < TotalHeight;

    public bool IsOccupiedOrOutOfBounds(int x, int y) =>
        x < 0 || x >= Width || y < 0 || y >= TotalHeight || _cells[y * Width + x] != CellKind.Empty;

    public bool CanPlace(ActivePiece piece)
    {
        var offsets = TetrominoData.GetCells(piece.Type, piece.Rotation);
        for (var i = 0; i < offsets.Length; i++)
        {
            var cx = piece.X + offsets[i].X;
            var cy = piece.Y + offsets[i].Y;
            if (IsOccupiedOrOutOfBounds(cx, cy))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Locks the piece onto the board and returns true if all 4 cells lie in the hidden buffer (y >= VisibleHeight).
    /// </summary>
    public bool LockPiece(ActivePiece piece)
    {
        var offsets = TetrominoData.GetCells(piece.Type, piece.Rotation);
        var kind = (CellKind)(byte)piece.Type;
        var allAboveVisible = true;

        for (var i = 0; i < offsets.Length; i++)
        {
            var cx = piece.X + offsets[i].X;
            var cy = piece.Y + offsets[i].Y;
            SetCell(cx, cy, kind);
            if (cy < VisibleHeight)
            {
                allAboveVisible = false;
            }
        }

        return allAboveVisible;
    }

    public int ClearFullLines() => ClearFullLines(out _);

    public int ClearFullLines(out uint clearedRowMask)
    {
        clearedRowMask = 0u;
        var writeRow = 0;
        var cleared = 0;

        for (var readRow = 0; readRow < TotalHeight; readRow++)
        {
            if (IsRowFull(readRow))
            {
                if (readRow < 32)
                {
                    clearedRowMask |= 1u << readRow;
                }

                cleared++;
                continue;
            }

            if (writeRow != readRow)
            {
                Array.Copy(_cells, readRow * Width, _cells, writeRow * Width, Width);
            }

            writeRow++;
        }

        if (cleared > 0)
        {
            Array.Clear(_cells, writeRow * Width, cleared * Width);
        }

        return cleared;
    }

    public bool IsCompletelyEmpty()
    {
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_cells[i] != CellKind.Empty)
            {
                return false;
            }
        }

        return true;
    }

    public int GetMaxOccupiedRow()
    {
        for (var y = TotalHeight - 1; y >= 0; y--)
        {
            var rowStart = y * Width;
            for (var x = 0; x < Width; x++)
            {
                if (_cells[rowStart + x] != CellKind.Empty)
                {
                    return y;
                }
            }
        }

        return -1;
    }

    /// <summary>
    /// Shifts all existing cells up by 1 row and inserts a garbage row at y = 0 with a single empty hole.
    /// Returns true if any non-empty cell in the top row (TotalHeight - 1) was pushed out.
    /// </summary>
    public bool PushGarbageRow(int holeColumn)
    {
        if (holeColumn < 0 || holeColumn >= Width)
        {
            throw new ArgumentOutOfRangeException(nameof(holeColumn));
        }

        var overflowed = false;
        var topRowStart = (TotalHeight - 1) * Width;
        for (var x = 0; x < Width; x++)
        {
            if (_cells[topRowStart + x] != CellKind.Empty)
            {
                overflowed = true;
                break;
            }
        }

        Array.Copy(_cells, 0, _cells, Width, (TotalHeight - 1) * Width);

        for (var x = 0; x < Width; x++)
        {
            _cells[x] = x == holeColumn ? CellKind.Empty : CellKind.Garbage;
        }

        return overflowed;
    }

    public void PackNibbles(Span<byte> dest)
    {
        if (dest.Length < GridNibblesLength)
        {
            throw new ArgumentException($"Destination must be at least {GridNibblesLength} bytes.", nameof(dest));
        }

        var totalCells = SnapshotRows * Width;
        for (var i = 0; i < totalCells; i += 2)
        {
            var low = (byte)_cells[i] & 0x0F;
            var high = (byte)_cells[i + 1] & 0x0F;
            dest[i >> 1] = (byte)(low | (high << 4));
        }
    }

    public void UnpackNibbles(ReadOnlySpan<byte> src)
    {
        if (src.Length < GridNibblesLength)
        {
            throw new ArgumentException($"Source must be at least {GridNibblesLength} bytes.", nameof(src));
        }

        Clear();
        var totalCells = SnapshotRows * Width;
        for (var i = 0; i < totalCells; i += 2)
        {
            var packed = src[i >> 1];
            _cells[i] = (CellKind)(packed & 0x0F);
            _cells[i + 1] = (CellKind)((packed >> 4) & 0x0F);
        }
    }

    private bool IsRowFull(int y)
    {
        var rowStart = y * Width;
        for (var x = 0; x < Width; x++)
        {
            if (_cells[rowStart + x] == CellKind.Empty)
            {
                return false;
            }
        }

        return true;
    }
}
