using Tetris.Core.Model;

namespace Tetris.Core.Rules;

/// <summary>
/// Standard SRS 90-degree and SRS+ 180-degree wall kick tables (+Y up) matching docs/DESIGN.md §3.5.
/// </summary>
public static class SrsWallKicks
{
    private static readonly Int2[] NoKick = [new(0, 0)];

    // JLSTZ 90-degree kicks indexed by (int)from * 4 + (int)to
    private static readonly Int2[] Jlstz0ToR = [new(0, 0), new(-1, 0), new(-1, 1), new(0, -2), new(-1, -2)];
    private static readonly Int2[] JlstzRTo0 = [new(0, 0), new(1, 0), new(1, -1), new(0, 2), new(1, 2)];
    private static readonly Int2[] JlstzRTo2 = [new(0, 0), new(1, 0), new(1, -1), new(0, 2), new(1, 2)];
    private static readonly Int2[] Jlstz2ToR = [new(0, 0), new(-1, 0), new(-1, 1), new(0, -2), new(-1, -2)];
    private static readonly Int2[] Jlstz2ToL = [new(0, 0), new(1, 0), new(1, 1), new(0, -2), new(1, -2)];
    private static readonly Int2[] JlstzLTo2 = [new(0, 0), new(-1, 0), new(-1, -1), new(0, 2), new(-1, 2)];
    private static readonly Int2[] JlstzLTo0 = [new(0, 0), new(-1, 0), new(-1, -1), new(0, 2), new(-1, 2)];
    private static readonly Int2[] Jlstz0ToL = [new(0, 0), new(1, 0), new(1, 1), new(0, -2), new(1, -2)];

    // I 90-degree kicks
    private static readonly Int2[] I0ToR = [new(0, 0), new(-2, 0), new(1, 0), new(-2, -1), new(1, 2)];
    private static readonly Int2[] IRTo0 = [new(0, 0), new(2, 0), new(-1, 0), new(2, 1), new(-1, -2)];
    private static readonly Int2[] IRTo2 = [new(0, 0), new(-1, 0), new(2, 0), new(-1, 2), new(2, -1)];
    private static readonly Int2[] I2ToR = [new(0, 0), new(1, 0), new(-2, 0), new(1, -2), new(-2, 1)];
    private static readonly Int2[] I2ToL = [new(0, 0), new(2, 0), new(-1, 0), new(2, 1), new(-1, -2)];
    private static readonly Int2[] ILTo2 = [new(0, 0), new(-2, 0), new(1, 0), new(-2, -1), new(1, 2)];
    private static readonly Int2[] ILTo0 = [new(0, 0), new(1, 0), new(-2, 0), new(1, -2), new(-2, 1)];
    private static readonly Int2[] I0ToL = [new(0, 0), new(-1, 0), new(2, 0), new(-1, 2), new(2, -1)];

    // SRS+ 180-degree kicks
    private static readonly Int2[] Jlstz0To2 = [new(0, 0), new(0, 1), new(1, 1), new(-1, 1), new(1, 0), new(-1, 0)];
    private static readonly Int2[] Jlstz2To0 = [new(0, 0), new(0, -1), new(-1, -1), new(1, -1), new(-1, 0), new(1, 0)];
    private static readonly Int2[] JlstzRToL = [new(0, 0), new(1, 0), new(1, 2), new(1, 1), new(0, 2), new(0, 1)];
    private static readonly Int2[] JlstzLToR = [new(0, 0), new(-1, 0), new(-1, 2), new(-1, 1), new(0, 2), new(0, 1)];

    private static readonly Int2[] I0To2 = [new(0, 0), new(0, 1)];
    private static readonly Int2[] I2To0 = [new(0, 0), new(0, -1)];
    private static readonly Int2[] IRToL = [new(0, 0), new(1, 0)];
    private static readonly Int2[] ILToR = [new(0, 0), new(-1, 0)];

    public static ReadOnlySpan<Int2> GetKicks(PieceType type, RotationState from, RotationState to)
    {
        if (type == PieceType.O || from == to)
        {
            return NoKick;
        }

        if (type == PieceType.I)
        {
            return (from, to) switch
            {
                (RotationState.Spawn, RotationState.Right) => I0ToR,
                (RotationState.Right, RotationState.Spawn) => IRTo0,
                (RotationState.Right, RotationState.Reverse) => IRTo2,
                (RotationState.Reverse, RotationState.Right) => I2ToR,
                (RotationState.Reverse, RotationState.Left) => I2ToL,
                (RotationState.Left, RotationState.Reverse) => ILTo2,
                (RotationState.Left, RotationState.Spawn) => ILTo0,
                (RotationState.Spawn, RotationState.Left) => I0ToL,
                (RotationState.Spawn, RotationState.Reverse) => I0To2,
                (RotationState.Reverse, RotationState.Spawn) => I2To0,
                (RotationState.Right, RotationState.Left) => IRToL,
                (RotationState.Left, RotationState.Right) => ILToR,
                _ => NoKick,
            };
        }

        return (from, to) switch
        {
            (RotationState.Spawn, RotationState.Right) => Jlstz0ToR,
            (RotationState.Right, RotationState.Spawn) => JlstzRTo0,
            (RotationState.Right, RotationState.Reverse) => JlstzRTo2,
            (RotationState.Reverse, RotationState.Right) => Jlstz2ToR,
            (RotationState.Reverse, RotationState.Left) => Jlstz2ToL,
            (RotationState.Left, RotationState.Reverse) => JlstzLTo2,
            (RotationState.Left, RotationState.Spawn) => JlstzLTo0,
            (RotationState.Spawn, RotationState.Left) => Jlstz0ToL,
            (RotationState.Spawn, RotationState.Reverse) => Jlstz0To2,
            (RotationState.Reverse, RotationState.Spawn) => Jlstz2To0,
            (RotationState.Right, RotationState.Left) => JlstzRToL,
            (RotationState.Left, RotationState.Right) => JlstzLToR,
            _ => NoKick,
        };
    }
}
