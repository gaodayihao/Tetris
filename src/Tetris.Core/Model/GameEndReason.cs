namespace Tetris.Core.Model;

public enum GameEndReason : byte
{
    None = 0,
    BlockOut = 1,
    LockOut = 2,
    GarbageOverflow = 3,
    SprintCompleted = 4,
}
