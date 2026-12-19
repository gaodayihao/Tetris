namespace Tetris.Core.Model;

public readonly record struct ActivePiece(PieceType Type, RotationState Rotation, int X, int Y);
