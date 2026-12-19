using Tetris.Core.Model;

namespace Tetris.Core.Rules;

/// <summary>
/// 3-Corner T-Spin and T-Spin Mini detector matching docs/DESIGN.md §3.6.
/// </summary>
public static class TSpinDetector
{
    public static TSpinKind Detect(
        Board board,
        ActivePiece piece,
        bool lastMoveWasRotation,
        bool lastRotationWas90,
        int lastKickIndex)
    {
        if (piece.Type != PieceType.T || !lastMoveWasRotation)
        {
            return TSpinKind.None;
        }

        var cx = piece.X;
        var cy = piece.Y;

        var topLeft = board.IsOccupiedOrOutOfBounds(cx - 1, cy + 1);
        var topRight = board.IsOccupiedOrOutOfBounds(cx + 1, cy + 1);
        var bottomLeft = board.IsOccupiedOrOutOfBounds(cx - 1, cy - 1);
        var bottomRight = board.IsOccupiedOrOutOfBounds(cx + 1, cy - 1);

        var occupiedCount =
            (topLeft ? 1 : 0) +
            (topRight ? 1 : 0) +
            (bottomLeft ? 1 : 0) +
            (bottomRight ? 1 : 0);

        if (occupiedCount < 3)
        {
            return TSpinKind.None;
        }

        var bothFrontOccupied = piece.Rotation switch
        {
            RotationState.Spawn => topLeft && topRight,
            RotationState.Right => topRight && bottomRight,
            RotationState.Reverse => bottomLeft && bottomRight,
            RotationState.Left => topLeft && bottomLeft,
            _ => false,
        };

        if (bothFrontOccupied || (lastRotationWas90 && lastKickIndex == 4))
        {
            return TSpinKind.Full;
        }

        return TSpinKind.Mini;
    }
}
