using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;

namespace Tetris.Core.Practice;

/// <summary>
/// Pure C# practice session driving a single scripted T-Spin puzzle level.
/// Zero Godot/reflection/crypto dependencies.
/// </summary>
public sealed class TSpinPracticeSession
{
    private sealed class ScriptedPieceGenerator : IPieceGenerator
    {
        private readonly PieceType[] _queue;
        private int _index;

        public ScriptedPieceGenerator(PieceType[] queue)
        {
            _queue = queue;
        }

        public PieceType Next()
        {
            if (_index < _queue.Length)
            {
                return _queue[_index++];
            }

            return PieceType.O;
        }
    }

    private int _tSpinClearsAchieved;

    public TSpinPracticeSession(TSpinLevelDefinition level)
    {
        Level = level ?? throw new ArgumentNullException(nameof(level));
        Game = new TetrisGame(
            GameMode.Versus,
            seedOrFallback(level.LevelNumber),
            customGenerator: new ScriptedPieceGenerator(level.PieceQueue),
            comboTimeoutSeconds: 0.0);

        LoadBoardFromAscii(Game.Board, level.BoardTopDown);
        if (level.InitialPendingGarbage > 0)
        {
            Game.ReceiveGarbage(level.InitialPendingGarbage, holeColumn: 0);
        }

        Game.PieceLocked += OnPieceLocked;
        Game.GameEnded += OnGameEnded;
    }

    public TSpinLevelDefinition Level { get; }
    public TetrisGame Game { get; }
    public int PiecesUsed { get; private set; }
    public int TotalPieces => Level.PieceQueue.Length;
    public int RemainingPieces => Math.Max(0, TotalPieces - PiecesUsed);
    public int TSpinClearsAchieved => _tSpinClearsAchieved;
    public bool IsCompleted { get; private set; }
    public bool IsFailed { get; private set; }
    public string FailureReason { get; private set; } = string.Empty;
    public string LastSummaryText { get; private set; } = string.Empty;

    public event Action? Completed;
    public event Action<string>? Failed;

    public bool TryHold()
    {
        if (IsCompleted || IsFailed || !Level.AllowHold)
        {
            return false;
        }

        return Game.TryHold();
    }

    public bool ExecuteDemoAction(DemoAction action)
    {
        if (IsCompleted || IsFailed)
        {
            return false;
        }

        switch (action)
        {
            case DemoAction.MoveLeft:
                return Game.TryMoveHorizontal(-1);
            case DemoAction.MoveRight:
                return Game.TryMoveHorizontal(1);
            case DemoAction.SoftDrop:
                return Game.TrySoftDropStep();
            case DemoAction.HardDrop:
                Game.HardDrop();
                return true;
            case DemoAction.RotateCw:
                return Game.TryRotateCw();
            case DemoAction.RotateCcw:
                return Game.TryRotateCcw();
            case DemoAction.Rotate180:
                return Game.TryRotate180();
            case DemoAction.Hold:
                return TryHold();
            default:
                return false;
        }
    }

    /// <summary>
    /// Copies only the remaining real pieces belonging to this level (excluding internal filler O pieces).
    /// </summary>
    public void CopyRemainingNext(Span<PieceType> dest, out int count)
    {
        count = 0;
        var heldBonus = Game.HoldPiece.HasValue ? 1 : 0;
        var availableAhead = Math.Max(0, TotalPieces - PiecesUsed - 1 - heldBonus);
        var toShow = Math.Min(dest.Length, Math.Min(TetrisGame.NextPreviewCount, availableAhead));
        if (toShow <= 0)
        {
            return;
        }

        Span<PieceType> raw = stackalloc PieceType[TetrisGame.NextPreviewCount];
        Game.CopyNext(raw);
        for (var i = 0; i < toShow; i++)
        {
            dest[i] = raw[i];
        }

        count = toShow;
    }

    private void OnPieceLocked(ClearResult result)
    {
        if (IsCompleted || IsFailed)
        {
            return;
        }

        PiecesUsed++;

        if (result.TSpin != TSpinKind.None && result.LinesCleared > 0)
        {
            _tSpinClearsAchieved++;
        }

        if (CheckLevelGoal(result))
        {
            IsCompleted = true;
            LastSummaryText = BuildSuccessSummary(result);
            Completed?.Invoke();
            return;
        }

        if (Game.IsGameOver)
        {
            IsFailed = true;
            FailureReason = "方块溢出顶端，未完成本关目标";
            Failed?.Invoke(FailureReason);
        }
        else if (PiecesUsed >= TotalPieces)
        {
            IsFailed = true;
            FailureReason = BuildFailureReason(result);
            Failed?.Invoke(FailureReason);
        }
    }

    private void OnGameEnded(GameEndReason reason)
    {
        _ = reason;
        if (IsCompleted || IsFailed)
        {
            return;
        }

        IsFailed = true;
        FailureReason = "方块溢出顶端，未完成本关目标";
        Failed?.Invoke(FailureReason);
    }

    private bool CheckLevelGoal(in ClearResult result)
    {
        return Level.GoalKind switch
        {
            TSpinGoalKind.AnyTSpinClear =>
                result.TSpin != TSpinKind.None && result.LinesCleared >= Level.RequiredLines,

            TSpinGoalKind.FullTSpinClear =>
                result.TSpin == TSpinKind.Full && result.LinesCleared >= Level.RequiredLines,

            TSpinGoalKind.MiniTSpinClear =>
                result.TSpin == TSpinKind.Mini && result.LinesCleared >= Level.RequiredLines,

            TSpinGoalKind.BackToBackTSpins =>
                _tSpinClearsAchieved >= Level.RequiredTSpinClears
                && result.TSpin == TSpinKind.Full
                && result.IsBackToBack
                && result.LinesCleared >= Level.RequiredFinalLines,

            TSpinGoalKind.TSpinCancelGarbage =>
                result.TSpin == TSpinKind.Full
                && result.LinesCleared >= Level.RequiredLines
                && result.CancelledGarbage >= Level.RequiredCancelledGarbage,

            TSpinGoalKind.TSpinPerfectClear =>
                _tSpinClearsAchieved >= Level.RequiredTSpinClears
                && result.IsPerfectClear,

            _ => false,
        };
    }

    private static string BuildSuccessSummary(in ClearResult result)
    {
        var label = result.IsPerfectClear && result.TSpin == TSpinKind.None
            ? "PERFECT CLEAR!"
            : result.TSpin switch
            {
                TSpinKind.Full when result.LinesCleared == 3 => "T-SPIN TRIPLE!",
                TSpinKind.Full when result.LinesCleared == 2 => "T-SPIN DOUBLE!",
                TSpinKind.Full => "T-SPIN SINGLE!",
                TSpinKind.Mini when result.LinesCleared == 2 => "MINI T-SPIN DOUBLE!",
                TSpinKind.Mini => "MINI T-SPIN SINGLE!",
                _ => "CLEAR!",
            };

        var extra = string.Empty;
        if (result.IsPerfectClear) extra += " · 全消 PC";
        if (result.CancelledGarbage > 0) extra += $" · 抵消 {result.CancelledGarbage} 行";
        if (result.IsBackToBack) extra += " · B2B";
        return $"{label} · 消 {result.LinesCleared} 行 · 攻击 +{result.RawAttack}{extra}";
    }

    private string BuildFailureReason(in ClearResult last)
    {
        if (last.TSpin == TSpinKind.None)
        {
            return "方块已用完，未触发 T-Spin 消行";
        }

        if (Level.GoalKind == TSpinGoalKind.FullTSpinClear && last.TSpin == TSpinKind.Mini)
        {
            return "触发的是 Mini T-Spin，本关需要正式 T-Spin";
        }

        return $"方块已用完，未达成目标 ({Level.ObjectiveText})";
    }

    private static uint seedOrFallback(int levelNumber) => (uint)(1000 + levelNumber * 37);

    private static void LoadBoardFromAscii(Board board, string[] rowsTopDown)
    {
        board.Clear();
        for (var i = 0; i < rowsTopDown.Length; i++)
        {
            var y = rowsTopDown.Length - 1 - i;
            var row = rowsTopDown[i];
            for (var x = 0; x < Board.Width && x < row.Length; x++)
            {
                if (row[x] == '#')
                {
                    board.SetCell(x, y, CellKind.Garbage);
                }
            }
        }
    }
}
