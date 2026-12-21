namespace Tetris.Core.Model;

public readonly record struct ClearResult(
    int LinesCleared,
    TSpinKind TSpin,
    bool IsBackToBack,
    int Combo,
    bool IsPerfectClear,
    int ScoreDelta,
    int RawAttack,
    int CancelledGarbage,
    int OutgoingAttack,
    int OutgoingHoleColumn,
    int RisenGarbage,
    uint ClearedRowMask = 0);
