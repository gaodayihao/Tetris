using Tetris.Core.Model;

namespace Tetris.Core.Practice;

public enum TSpinGoalKind : byte
{
    AnyTSpinClear = 0,
    FullTSpinClear = 1,
    MiniTSpinClear = 2,
    BackToBackTSpins = 3,
    TSpinCancelGarbage = 4,
    TSpinPerfectClear = 5,
}

public sealed record TSpinLevelDefinition(
    int LevelNumber,
    string Title,
    string Category,
    string ObjectiveText,
    string HintText,
    string[] BoardTopDown,
    PieceType[] PieceQueue,
    bool AllowHold,
    int InitialPendingGarbage,
    TSpinGoalKind GoalKind,
    int RequiredLines,
    int RequiredTSpinClears = 1,
    int RequiredFinalLines = 0,
    int RequiredCancelledGarbage = 0);
