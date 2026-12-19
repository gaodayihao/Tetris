namespace Tetris.Core.Model;

public enum RotationState : byte
{
    Spawn = 0,
    Right = 1,
    Reverse = 2,
    Left = 3,
}

public static class RotationStateExtensions
{
    public static RotationState RotateCw(this RotationState state) => (RotationState)(((int)state + 1) & 3);

    public static RotationState RotateCcw(this RotationState state) => (RotationState)(((int)state + 3) & 3);

    public static RotationState Rotate180(this RotationState state) => (RotationState)(((int)state + 2) & 3);
}
