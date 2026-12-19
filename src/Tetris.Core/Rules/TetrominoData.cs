using Tetris.Core.Model;

namespace Tetris.Core.Rules;

/// <summary>
/// SRS piece shapes (+Y up) and spawn coordinates matching docs/DESIGN.md §3.2 &amp; §3.4.
/// </summary>
public static class TetrominoData
{
    private static readonly Int2[][][] Shapes =
    [
        // Index 0 unused (PieceType starts at 1)
        [],
        // I (4x4 bounding box)
        [
            [new(0, 2), new(1, 2), new(2, 2), new(3, 2)],
            [new(2, 3), new(2, 2), new(2, 1), new(2, 0)],
            [new(0, 1), new(1, 1), new(2, 1), new(3, 1)],
            [new(1, 3), new(1, 2), new(1, 1), new(1, 0)],
        ],
        // O
        [
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
        ],
        // T
        [
            [new(-1, 0), new(0, 0), new(1, 0), new(0, 1)],
            [new(0, 1), new(0, 0), new(0, -1), new(1, 0)],
            [new(-1, 0), new(0, 0), new(1, 0), new(0, -1)],
            [new(0, 1), new(0, 0), new(0, -1), new(-1, 0)],
        ],
        // S
        [
            [new(0, 1), new(1, 1), new(-1, 0), new(0, 0)],
            [new(0, 1), new(0, 0), new(1, 0), new(1, -1)],
            [new(0, 0), new(1, 0), new(-1, -1), new(0, -1)],
            [new(-1, 1), new(-1, 0), new(0, 0), new(0, -1)],
        ],
        // Z
        [
            [new(-1, 1), new(0, 1), new(0, 0), new(1, 0)],
            [new(1, 1), new(0, 0), new(1, 0), new(0, -1)],
            [new(-1, 0), new(0, 0), new(0, -1), new(1, -1)],
            [new(0, 1), new(-1, 0), new(0, 0), new(-1, -1)],
        ],
        // J
        [
            [new(-1, 1), new(-1, 0), new(0, 0), new(1, 0)],
            [new(0, 1), new(1, 1), new(0, 0), new(0, -1)],
            [new(-1, 0), new(0, 0), new(1, 0), new(1, -1)],
            [new(0, 1), new(0, 0), new(-1, -1), new(0, -1)],
        ],
        // L
        [
            [new(1, 1), new(-1, 0), new(0, 0), new(1, 0)],
            [new(0, 1), new(0, 0), new(0, -1), new(1, -1)],
            [new(-1, 0), new(0, 0), new(1, 0), new(-1, -1)],
            [new(-1, 1), new(0, 1), new(0, 0), new(0, -1)],
        ],
    ];

    public static ReadOnlySpan<Int2> GetCells(PieceType type, RotationState rotation) =>
        Shapes[(int)type][(int)rotation];

    public static ActivePiece GetSpawnPiece(PieceType type) => type switch
    {
        PieceType.I => new ActivePiece(type, RotationState.Spawn, 3, 18),
        _ => new ActivePiece(type, RotationState.Spawn, 4, 20),
    };
}
