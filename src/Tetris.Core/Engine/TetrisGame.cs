using Tetris.Core.Model;
using Tetris.Core.Rules;

namespace Tetris.Core.Engine;

/// <summary>
/// Pure C# deterministic Tetris game state machine matching docs/DESIGN.md §3–§5.
/// Contains zero static mutable state.
/// </summary>
public sealed class TetrisGame
{
    public const int NextPreviewCount = 4;
    public const double LockDelaySeconds = 0.5;
    public const int MaxLockResets = 15;
    public const double DefaultComboTimeoutSeconds = 2.0;
    public const int SprintTargetLines = 40;
    public const int DangerLevel1Row = 15;
    public const int DangerLevel2Row = 17;

    private readonly IPieceGenerator _generator;
    private readonly Queue<PieceType> _nextQueue = new(8);
    private readonly List<int> _riseHolesScratch = new(GarbageQueue.MaxRisePerLock);
    private DeterministicRng _garbageRng;

    private double _gravityAccumulator;
    private double _lockTimer;
    private double _comboTimer;
    private int _lockResetCount;
    private int _minYReached;
    private bool _lastMoveWasRotation;
    private bool _lastRotationWas90;
    private int _lastKickIndex;
    private bool _b2bActive;
    private bool _gameEndedRaised;

    public TetrisGame(
        GameMode mode,
        uint pieceSeed,
        uint? garbageSeed = null,
        IPieceGenerator? customGenerator = null,
        double comboTimeoutSeconds = DefaultComboTimeoutSeconds)
    {
        Mode = mode;
        Board = new Board();
        Garbage = new GarbageQueue();
        _generator = customGenerator ?? new Bag7Randomizer(pieceSeed);
        _garbageRng = new DeterministicRng(garbageSeed ?? (pieceSeed ^ 0xA5A5A5A5u));
        ComboTimeoutSeconds = (double.IsNaN(comboTimeoutSeconds) || comboTimeoutSeconds <= 0.0) ? 0.0 : comboTimeoutSeconds;
        Level = 1;
        Combo = -1;

        RefillNextQueue();
        SpawnNextPiece(raiseGameEndedImmediately: false);
    }

    public GameMode Mode { get; }
    public Board Board { get; }
    public GarbageQueue Garbage { get; }

    public ActivePiece Active { get; private set; }
    public PieceType? HoldPiece { get; private set; }
    public bool HoldUsedThisTurn { get; private set; }

    public int Score { get; private set; }
    public int LinesCleared { get; private set; }
    public int Level { get; private set; }
    public int Combo { get; private set; }
    public double ComboTimeoutSeconds { get; }
    public bool HasComboTimeLimit => ComboTimeoutSeconds > 0.0;
    public double ComboRemainingSeconds => Combo >= 0 && HasComboTimeLimit ? Math.Max(0.0, ComboTimeoutSeconds - _comboTimer) : 0.0;
    public bool IsBackToBackActive => _b2bActive;
    public int PiecesPlaced { get; private set; }
    public int TSpinCount { get; private set; }
    public int TSpinMiniCount { get; private set; }
    public int PerfectClearCount { get; private set; }
    public double ElapsedSeconds { get; private set; }

    public bool IsGameOver { get; private set; }
    public GameEndReason EndReason { get; private set; }
    public ClearResult LastClear { get; private set; }

    public int LockResetCount => _lockResetCount;
    public double LockTimer => _lockTimer;

    public event Action<ClearResult>? PieceLocked;
    public event Action<GameEndReason>? GameEnded;

    public PieceType GetNext(int index)
    {
        if (index < 0 || index >= NextPreviewCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        RefillNextQueue();
        var i = 0;
        foreach (var piece in _nextQueue)
        {
            if (i == index)
            {
                return piece;
            }

            i++;
        }

        throw new InvalidOperationException("Next queue underflow.");
    }

    public void CopyNext(Span<PieceType> dest)
    {
        if (dest.Length < NextPreviewCount)
        {
            throw new ArgumentException($"Destination must hold at least {NextPreviewCount} pieces.", nameof(dest));
        }

        RefillNextQueue();
        var i = 0;
        foreach (var piece in _nextQueue)
        {
            if (i >= NextPreviewCount)
            {
                break;
            }

            dest[i++] = piece;
        }
    }

    public int GetGhostY()
    {
        var ghost = Active;
        while (Board.CanPlace(ghost with { Y = ghost.Y - 1 }))
        {
            ghost = ghost with { Y = ghost.Y - 1 };
        }

        return ghost.Y;
    }

    public bool IsGrounded() => !Board.CanPlace(Active with { Y = Active.Y - 1 });

    /// <summary>
    /// True if the Next[0] spawn preview overlaps existing cells in the buffer/board (R9 warning).
    /// </summary>
    public bool IsNextSpawnBlocked() => !Board.CanPlace(TetrominoData.GetSpawnPiece(GetNext(0)));

    /// <summary>
    /// Effective danger row matching docs/DESIGN.md §6.5 (R15):
    /// maxOccupiedRow + min(pendingGarbage, 8).
    /// </summary>
    public int GetEffectiveDangerRow()
    {
        var maxRow = Board.GetMaxOccupiedRow();
        if (maxRow < 0 && Garbage.TotalLines == 0)
        {
            return -1;
        }

        var pendingClamped = Math.Min(Garbage.TotalLines, GarbageQueue.MaxRisePerLock);
        return (maxRow < 0 ? -1 : maxRow) + pendingClamped;
    }

    public void ReceiveGarbage(int lines, int holeColumn)
    {
        if (IsGameOver)
        {
            return;
        }

        Garbage.Enqueue(lines, holeColumn);
    }

    public bool TryMoveHorizontal(int dx)
    {
        if (IsGameOver || dx == 0)
        {
            return false;
        }

        var step = Math.Sign(dx);
        var moved = false;
        var remaining = Math.Abs(dx);

        for (var i = 0; i < remaining; i++)
        {
            var candidate = Active with { X = Active.X + step };
            if (!Board.CanPlace(candidate))
            {
                break;
            }

            Active = candidate;
            moved = true;
            _lastMoveWasRotation = false;
            HandleLockResetOnTransform();
        }

        return moved;
    }

    public bool TryRotateCw() => TryRotate(Active.Rotation.RotateCw(), is90: true);

    public bool TryRotateCcw() => TryRotate(Active.Rotation.RotateCcw(), is90: true);

    public bool TryRotate180() => TryRotate(Active.Rotation.Rotate180(), is90: false);

    public bool TrySoftDropStep()
    {
        if (IsGameOver)
        {
            return false;
        }

        var candidate = Active with { Y = Active.Y - 1 };
        if (!Board.CanPlace(candidate))
        {
            return false;
        }

        Active = candidate;
        Score += 1;
        _gravityAccumulator = 0;
        _lastMoveWasRotation = false;
        _lockTimer = 0;
        if (Active.Y < _minYReached)
        {
            _minYReached = Active.Y;
            _lockResetCount = 0;
        }

        return true;
    }

    public int HardDrop()
    {
        if (IsGameOver)
        {
            return 0;
        }

        var ghostY = GetGhostY();
        var distance = Active.Y - ghostY;
        if (distance > 0)
        {
            Active = Active with { Y = ghostY };
            Score += distance * 2;
            _lastMoveWasRotation = false;
            if (Active.Y < _minYReached)
            {
                _minYReached = Active.Y;
                _lockResetCount = 0;
            }
        }

        LockAndAdvance();
        return distance;
    }

    public bool TryHold()
    {
        if (IsGameOver || HoldUsedThisTurn)
        {
            return false;
        }

        var currentType = Active.Type;
        HoldUsedThisTurn = true;
        _lastMoveWasRotation = false;
        _lastRotationWas90 = false;
        _lastKickIndex = 0;
        _gravityAccumulator = 0;
        _lockTimer = 0;
        _lockResetCount = 0;

        if (HoldPiece is null)
        {
            HoldPiece = currentType;
            SpawnNextPiece(raiseGameEndedImmediately: true);
        }
        else
        {
            var swapType = HoldPiece.Value;
            HoldPiece = currentType;
            SpawnPiece(swapType, raiseGameEndedImmediately: true);
        }

        return true;
    }

    public void Tick(double deltaSeconds, bool softDropHeld = false, double softDropFactor = 20.0)
    {
        if (IsGameOver || deltaSeconds <= 0)
        {
            return;
        }

        ElapsedSeconds += deltaSeconds;

        if (HasComboTimeLimit && Combo >= 0)
        {
            _comboTimer += deltaSeconds;
            if (_comboTimer > ComboTimeoutSeconds)
            {
                Combo = -1;
                _comboTimer = 0;
            }
        }

        var baseSecondsPerRow = GravityTable.GetSecondsPerRow(Mode == GameMode.Sprint40L ? 1 : Level);
        var secondsPerRow = baseSecondsPerRow;
        if (softDropHeld)
        {
            if (softDropFactor <= 0 || double.IsInfinity(softDropFactor))
            {
                while (TrySoftDropStep())
                {
                }
            }
            else
            {
                secondsPerRow /= softDropFactor;
            }
        }

        if (!IsGrounded())
        {
            var rowsPerSecond = 1.0 / secondsPerRow;
            _gravityAccumulator += deltaSeconds * rowsPerSecond;
            while (_gravityAccumulator >= 1.0 && !IsGrounded())
            {
                _gravityAccumulator -= 1.0;
                var nextPos = Active with { Y = Active.Y - 1 };
                if (!Board.CanPlace(nextPos))
                {
                    break;
                }

                Active = nextPos;
                if (softDropHeld)
                {
                    Score += 1;
                }

                _lastMoveWasRotation = false;
                if (Active.Y < _minYReached)
                {
                    _minYReached = Active.Y;
                    _lockResetCount = 0;
                }
            }

            if (!IsGrounded())
            {
                _lockTimer = 0;
            }
            else
            {
                _gravityAccumulator = 0;
            }
        }
        else
        {
            var effectiveLockDelay = Math.Max(LockDelaySeconds, baseSecondsPerRow);
            _gravityAccumulator = 0;
            _lockTimer += deltaSeconds;
            if (_lockTimer >= effectiveLockDelay || _lockResetCount >= MaxLockResets)
            {
                LockAndAdvance();
            }
        }
    }

    private bool TryRotate(RotationState targetRotation, bool is90)
    {
        if (IsGameOver)
        {
            return false;
        }

        var kicks = SrsWallKicks.GetKicks(Active.Type, Active.Rotation, targetRotation);
        for (var i = 0; i < kicks.Length; i++)
        {
            var candidate = new ActivePiece(
                Active.Type,
                targetRotation,
                Active.X + kicks[i].X,
                Active.Y + kicks[i].Y);

            if (!Board.CanPlace(candidate))
            {
                continue;
            }

            Active = candidate;
            _lastMoveWasRotation = true;
            _lastRotationWas90 = is90;
            _lastKickIndex = i;
            if (Active.Y < _minYReached)
            {
                _minYReached = Active.Y;
                _lockResetCount = 0;
            }

            HandleLockResetOnTransform();
            return true;
        }

        return false;
    }

    private void HandleLockResetOnTransform()
    {
        if (_lockTimer > 0 || IsGrounded())
        {
            _lockTimer = 0;
            _lockResetCount++;
            if (_lockResetCount >= MaxLockResets && IsGrounded())
            {
                LockAndAdvance();
            }
        }
    }

    private void LockAndAdvance()
    {
        var tSpin = TSpinDetector.Detect(Board, Active, _lastMoveWasRotation, _lastRotationWas90, _lastKickIndex);
        if (tSpin == TSpinKind.Full)
        {
            TSpinCount++;
        }
        else if (tSpin == TSpinKind.Mini)
        {
            TSpinMiniCount++;
        }

        var isLockOut = Board.LockPiece(Active);
        var cleared = Board.ClearFullLines(out var clearedRowMask);
        PiecesPlaced++;

        if (cleared == 0 && isLockOut)
        {
            LastClear = new ClearResult(0, tSpin, false, -1, false, 0, 0, 0, 0, -1, 0);
            MarkGameOver(GameEndReason.LockOut);
            PieceLocked?.Invoke(LastClear);
            RaiseGameEndedIfNeeded();
            return;
        }

        var isPerfectClear = cleared > 0 && Board.IsCompletelyEmpty();
        if (isPerfectClear)
        {
            PerfectClearCount++;
        }

        bool applyB2B;
        int rawAttack;
        if (cleared > 0)
        {
            var withinWindow = !HasComboTimeLimit || _comboTimer <= ComboTimeoutSeconds;
            Combo = (Combo >= 0 && withinWindow) ? Combo + 1 : 0;
            _comboTimer = 0;
            var qualifiesB2B = ScoreCalculator.IsBackToBackAction(cleared, tSpin);
            applyB2B = qualifiesB2B && _b2bActive;
            rawAttack = AttackCalculator.Calculate(cleared, tSpin, applyB2B, Combo, isPerfectClear);
            _b2bActive = qualifiesB2B;
        }
        else
        {
            Combo = -1;
            _comboTimer = 0;
            applyB2B = false;
            rawAttack = 0;
        }

        var scoreDelta = ScoreCalculator.Calculate(cleared, tSpin, applyB2B, Combo, isPerfectClear, Level);
        Score += scoreDelta;
        LinesCleared += cleared;

        if (Mode == GameMode.Marathon)
        {
            Level = 1 + (LinesCleared / 10);
        }

        var cancelled = 0;
        var outgoing = 0;
        var outgoingHole = -1;
        var risen = 0;

        if (cleared > 0)
        {
            if (rawAttack > 0)
            {
                (cancelled, outgoing) = Garbage.Cancel(rawAttack);
                if (outgoing > 0)
                {
                    outgoingHole = _garbageRng.NextInt(Board.Width);
                }
            }
        }
        else if (Garbage.TotalLines > 0)
        {
            _riseHolesScratch.Clear();
            risen = Garbage.PopForRise(GarbageQueue.MaxRisePerLock, _riseHolesScratch);
            var overflowed = false;
            for (var i = 0; i < _riseHolesScratch.Count; i++)
            {
                if (Board.PushGarbageRow(_riseHolesScratch[i]))
                {
                    overflowed = true;
                }
            }

            if (overflowed)
            {
                LastClear = new ClearResult(0, tSpin, applyB2B, Combo, false, scoreDelta, 0, 0, 0, -1, risen);
                MarkGameOver(GameEndReason.GarbageOverflow);
                PieceLocked?.Invoke(LastClear);
                RaiseGameEndedIfNeeded();
                return;
            }
        }

        LastClear = new ClearResult(
            cleared,
            tSpin,
            applyB2B,
            Combo,
            isPerfectClear,
            scoreDelta,
            rawAttack,
            cancelled,
            outgoing,
            outgoingHole,
            risen,
            clearedRowMask);

        if (Mode == GameMode.Sprint40L && LinesCleared >= SprintTargetLines)
        {
            MarkGameOver(GameEndReason.SprintCompleted);
            PieceLocked?.Invoke(LastClear);
            RaiseGameEndedIfNeeded();
            return;
        }

        HoldUsedThisTurn = false;
        _gravityAccumulator = 0;
        _lockTimer = 0;
        _lockResetCount = 0;
        _lastMoveWasRotation = false;
        _lastRotationWas90 = false;
        _lastKickIndex = 0;

        SpawnNextPiece(raiseGameEndedImmediately: false);
        PieceLocked?.Invoke(LastClear);
        RaiseGameEndedIfNeeded();
    }

    private void SpawnNextPiece(bool raiseGameEndedImmediately)
    {
        RefillNextQueue();
        var nextType = _nextQueue.Dequeue();
        RefillNextQueue();
        SpawnPiece(nextType, raiseGameEndedImmediately);
    }

    private void SpawnPiece(PieceType type, bool raiseGameEndedImmediately)
    {
        Active = TetrominoData.GetSpawnPiece(type);
        _minYReached = Active.Y;
        _lockTimer = 0;
        _lockResetCount = 0;
        _gravityAccumulator = 0;

        if (!Board.CanPlace(Active))
        {
            MarkGameOver(GameEndReason.BlockOut);
            if (raiseGameEndedImmediately)
            {
                RaiseGameEndedIfNeeded();
            }
        }
    }

    private void RefillNextQueue()
    {
        while (_nextQueue.Count < NextPreviewCount + 1)
        {
            _nextQueue.Enqueue(_generator.Next());
        }
    }

    private void MarkGameOver(GameEndReason reason)
    {
        if (IsGameOver)
        {
            return;
        }

        IsGameOver = true;
        EndReason = reason;
    }

    private void RaiseGameEndedIfNeeded()
    {
        if (!IsGameOver || _gameEndedRaised)
        {
            return;
        }

        _gameEndedRaised = true;
        GameEnded?.Invoke(EndReason);
    }
}
