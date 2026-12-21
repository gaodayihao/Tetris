using Tetris.Godot.Persistence;

namespace Tetris.Godot.GameInput;

/// <summary>
/// Unified multi-source DAS/ARR processor supporting Keyboard, Gamepad D-Pad/Stick, and Virtual Touch Pad.
/// Tracks held state per InputSource bitmask so simultaneous inputs release cleanly without canceling each other.
/// </summary>
public sealed class DasArrProcessor
{
    public const double HardDropDebounceSeconds = 0.20;
    private const int DefaultDasMs = 150;
    private const int DefaultArrMs = 33;
    private const int MaxInstantMoves = 10;

    private int _leftMask;
    private int _rightMask;
    private int _downMask;

    private int _heldDir;
    private double _dasTimer;
    private double _arrTimer;
    private bool _dasCharged;
    private double _hardDropCooldown;

    public int DasMs { get; set; } = DefaultDasMs;
    public int ArrMs { get; set; } = DefaultArrMs;
    public bool IsSoftDropHeld => _downMask != 0;

    public Func<int, bool>? TryMoveHorizontal { get; set; }
    public event Action? HorizontalMoved;
    public event Action<GameInputAction>? DiscreteActionTriggered;

    public void ApplySettings(SettingsData settings)
    {
        DasMs = Math.Clamp(settings.DasMs, 50, 300);
        ArrMs = Math.Clamp(settings.ArrMs, 0, 100);
    }

    public void SetActionHeld(InputSource source, GameInputAction action, bool pressed)
    {
        var bit = 1 << (int)source;
        switch (action)
        {
            case GameInputAction.MoveLeft:
                if (pressed)
                {
                    _hardDropCooldown = 0.0;
                }

                UpdateHorizontalMask(ref _leftMask, bit, -1, pressed);
                break;
            case GameInputAction.MoveRight:
                if (pressed)
                {
                    _hardDropCooldown = 0.0;
                }

                UpdateHorizontalMask(ref _rightMask, bit, 1, pressed);
                break;
            case GameInputAction.SoftDrop:
                var wasHeld = _downMask != 0;
                if (pressed)
                {
                    _hardDropCooldown = 0.0;
                    _downMask |= bit;
                    if (!wasHeld)
                    {
                        DiscreteActionTriggered?.Invoke(GameInputAction.SoftDrop);
                    }
                }
                else
                {
                    _downMask &= ~bit;
                }

                break;
            case GameInputAction.HardDrop:
                if (pressed && _hardDropCooldown <= 0.0)
                {
                    _hardDropCooldown = HardDropDebounceSeconds;
                    DiscreteActionTriggered?.Invoke(GameInputAction.HardDrop);
                }

                break;
            case GameInputAction.RotateCcw:
            case GameInputAction.RotateCw:
            case GameInputAction.Rotate180:
            case GameInputAction.Hold:
                if (pressed)
                {
                    _hardDropCooldown = 0.0;
                    DiscreteActionTriggered?.Invoke(action);
                }

                break;
            case GameInputAction.Pause:
            case GameInputAction.Restart:
                if (pressed)
                {
                    DiscreteActionTriggered?.Invoke(action);
                }

                break;
        }
    }

    public void ClearSource(InputSource source)
    {
        var bit = 1 << (int)source;
        var prevLeft = (_leftMask & bit) != 0;
        var prevRight = (_rightMask & bit) != 0;
        _leftMask &= ~bit;
        _rightMask &= ~bit;
        _downMask &= ~bit;

        if (prevLeft && _heldDir == -1 && _leftMask == 0)
        {
            SetDirection(_rightMask != 0 ? 1 : 0);
        }
        else if (prevRight && _heldDir == 1 && _rightMask == 0)
        {
            SetDirection(_leftMask != 0 ? -1 : 0);
        }
    }

    public void Reset()
    {
        _leftMask = 0;
        _rightMask = 0;
        _downMask = 0;
        _heldDir = 0;
        _dasTimer = 0;
        _arrTimer = 0;
        _dasCharged = false;
        _hardDropCooldown = 0.0;
    }

    public void Update(double delta)
    {
        if (_hardDropCooldown > 0.0)
        {
            _hardDropCooldown = Math.Max(0.0, _hardDropCooldown - delta);
        }

        if (_heldDir == 0 || TryMoveHorizontal is null)
        {
            return;
        }

        var dasSec = DasMs / 1000.0;
        var arrSec = ArrMs / 1000.0;

        if (!_dasCharged)
        {
            _dasTimer += delta;
            if (_dasTimer >= dasSec)
            {
                _dasCharged = true;
                _arrTimer = _dasTimer - dasSec;
                TriggerArrStep(arrSec);
            }
        }
        else
        {
            _arrTimer += delta;
            TriggerArrStep(arrSec);
        }
    }

    private void UpdateHorizontalMask(ref int mask, int bit, int dir, bool pressed)
    {
        var oppositeHeld = dir == -1 ? _rightMask != 0 : _leftMask != 0;
        if (pressed)
        {
            var wasThisDirActive = mask != 0;
            mask |= bit;
            if (!wasThisDirActive || _heldDir != dir)
            {
                SetDirection(dir);
            }
        }
        else
        {
            mask &= ~bit;
            if (mask == 0 && _heldDir == dir)
            {
                SetDirection(oppositeHeld ? -dir : 0);
            }
        }
    }

    private void SetDirection(int dir)
    {
        _heldDir = dir;
        _dasTimer = 0;
        _arrTimer = 0;
        _dasCharged = false;

        if (dir != 0 && TryMoveHorizontal is not null && TryMoveHorizontal(dir))
        {
            HorizontalMoved?.Invoke();
        }
    }

    private void TriggerArrStep(double arrSec)
    {
        if (TryMoveHorizontal is null)
        {
            return;
        }

        if (arrSec <= 0.0001)
        {
            var moved = false;
            for (var i = 0; i < MaxInstantMoves; i++)
            {
                if (!TryMoveHorizontal(_heldDir))
                {
                    break;
                }

                moved = true;
            }

            if (moved)
            {
                HorizontalMoved?.Invoke();
            }

            _arrTimer = 0;
            return;
        }

        while (_arrTimer >= arrSec)
        {
            _arrTimer -= arrSec;
            if (TryMoveHorizontal(_heldDir))
            {
                HorizontalMoved?.Invoke();
            }
            else
            {
                break;
            }
        }
    }
}
