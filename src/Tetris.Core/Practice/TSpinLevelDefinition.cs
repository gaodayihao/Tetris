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

public enum DemoAction : byte
{
    MoveLeft = 0,
    MoveRight = 1,
    SoftDrop = 2,
    HardDrop = 3,
    RotateCw = 4,
    RotateCcw = 5,
    Rotate180 = 6,
    Hold = 7,
}

public readonly record struct DemoStep(DemoAction Action, int Count = 1, string? Caption = null);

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
    int RequiredCancelledGarbage = 0,
    DemoStep[]? SolutionSteps = null);
