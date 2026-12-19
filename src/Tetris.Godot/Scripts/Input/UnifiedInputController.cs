using Godot;
using Tetris.Godot.Persistence;

namespace Tetris.Godot.GameInput;

/// <summary>
/// Unified gameplay input node combining Keyboard, Gamepad (D-Pad/Stick/Triggers), and VirtualPad (R5, R6).
/// Routes held actions through DasArrProcessor and emits discrete actions (Pause/Restart/Rotate/Hold/HardDrop).
/// </summary>
public sealed partial class UnifiedInputController : Node
{
    private const float StickPressDeadzone = 0.5f;
    private const float StickReleaseDeadzone = 0.35f;
    private const float StickHardDropXLimit = 0.45f;
    private const float TriggerPressThreshold = 0.5f;
    private const float TriggerReleaseThreshold = 0.3f;

    private VirtualPad? _virtualPad;
    private bool _gameplayInputEnabled = true;

    // Analog stick & trigger latch states (per direction/side)
    private float _stickX;
    private float _stickY;
    private bool _stickLeft;
    private bool _stickRight;
    private bool _stickDown;
    private bool _stickUpLatched;
    private bool _triggerLeftLatched;
    private bool _triggerRightLatched;

    public DasArrProcessor DasArr { get; } = new();

    public bool GameplayInputEnabled
    {
        get => _gameplayInputEnabled;
        set
        {
            if (_gameplayInputEnabled == value)
            {
                return;
            }

            _gameplayInputEnabled = value;
            if (!value)
            {
                DasArr.Reset();
                ResetAnalogLatches();
                _virtualPad?.ResetTouches();
            }
        }
    }

    public event Action<GameInputAction>? SystemActionTriggered;

    public override void _ExitTree()
    {
        if (_virtualPad is not null)
        {
            _virtualPad.ActionStateChanged -= OnVirtualPadAction;
            _virtualPad = null;
        }
    }

    public void BindVirtualPad(VirtualPad pad)
    {
        if (_virtualPad is not null)
        {
            _virtualPad.ActionStateChanged -= OnVirtualPadAction;
        }

        _virtualPad = pad;
        _virtualPad.ActionStateChanged += OnVirtualPadAction;
    }

    public void ApplySettings(SettingsData settings)
    {
        DasArr.ApplySettings(settings);
    }

    public void ClearGamepadState()
    {
        DasArr.ClearSource(InputSource.GamepadDpad);
        DasArr.ClearSource(InputSource.GamepadStick);
        ResetAnalogLatches();
    }

    public void ResetAll()
    {
        DasArr.Reset();
        ResetAnalogLatches();
        _virtualPad?.ResetTouches();
    }

    public void Tick(double delta)
    {
        if (!_gameplayInputEnabled)
        {
            return;
        }

        DasArr.Update(delta);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey key when !key.Echo:
                HandleKeyboard(key);
                break;
            case InputEventJoypadButton joyBtn:
                HandleJoypadButton(joyBtn);
                break;
            case InputEventJoypadMotion joyMotion:
                HandleJoypadMotion(joyMotion);
                break;
        }
    }

    private void OnVirtualPadAction(GameInputAction action, bool pressed)
    {
        if (!_gameplayInputEnabled)
        {
            return;
        }

        DasArr.SetActionHeld(InputSource.VirtualPad, action, pressed);
    }

    private void HandleKeyboard(InputEventKey key)
    {
        if (key.Keycode == Key.Escape)
        {
            if (key.Pressed)
            {
                SystemActionTriggered?.Invoke(GameInputAction.Pause);
            }

            return;
        }

        if (key.Keycode == Key.R)
        {
            if (key.Pressed)
            {
                SystemActionTriggered?.Invoke(GameInputAction.Restart);
            }

            return;
        }

        if (!_gameplayInputEnabled)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Left:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.MoveLeft, key.Pressed);
                break;
            case Key.Right:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.MoveRight, key.Pressed);
                break;
            case Key.Down:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.SoftDrop, key.Pressed);
                break;
            case Key.Space:
            case Key.Up:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.HardDrop, key.Pressed);
                break;
            case Key.Z:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.RotateCcw, key.Pressed);
                break;
            case Key.X:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.RotateCw, key.Pressed);
                break;
            case Key.A:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.Rotate180, key.Pressed);
                break;
            case Key.C:
            case Key.Shift:
                DasArr.SetActionHeld(InputSource.Keyboard, GameInputAction.Hold, key.Pressed);
                break;
        }
    }

    private void HandleJoypadButton(InputEventJoypadButton joyBtn)
    {
        if (joyBtn.ButtonIndex == JoyButton.Start)
        {
            if (joyBtn.Pressed)
            {
                SystemActionTriggered?.Invoke(GameInputAction.Pause);
            }

            return;
        }

        if (!_gameplayInputEnabled)
        {
            return;
        }

        switch (joyBtn.ButtonIndex)
        {
            case JoyButton.DpadLeft:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.MoveLeft, joyBtn.Pressed);
                break;
            case JoyButton.DpadRight:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.MoveRight, joyBtn.Pressed);
                break;
            case JoyButton.DpadDown:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.SoftDrop, joyBtn.Pressed);
                break;
            case JoyButton.DpadUp:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.HardDrop, joyBtn.Pressed);
                break;
            case JoyButton.A:
            case JoyButton.X:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.RotateCcw, joyBtn.Pressed);
                break;
            case JoyButton.B:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.RotateCw, joyBtn.Pressed);
                break;
            case JoyButton.Y:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.Rotate180, joyBtn.Pressed);
                break;
            case JoyButton.LeftShoulder:
            case JoyButton.RightShoulder:
                DasArr.SetActionHeld(InputSource.GamepadDpad, GameInputAction.Hold, joyBtn.Pressed);
                break;
        }
    }

    private void HandleJoypadMotion(InputEventJoypadMotion motion)
    {
        if (!_gameplayInputEnabled)
        {
            return;
        }

        switch (motion.Axis)
        {
            case JoyAxis.LeftX:
                _stickX = motion.AxisValue;
                UpdateStickHorizontal();
                break;
            case JoyAxis.LeftY:
                _stickY = motion.AxisValue;
                UpdateStickVertical();
                break;
            case JoyAxis.TriggerLeft:
                UpdateTrigger(ref _triggerLeftLatched, motion.AxisValue);
                break;
            case JoyAxis.TriggerRight:
                UpdateTrigger(ref _triggerRightLatched, motion.AxisValue);
                break;
        }
    }

    private void UpdateStickHorizontal()
    {
        var wantLeft = _stickLeft ? _stickX <= -StickReleaseDeadzone : _stickX <= -StickPressDeadzone;
        var wantRight = _stickRight ? _stickX >= StickReleaseDeadzone : _stickX >= StickPressDeadzone;

        if (wantLeft != _stickLeft)
        {
            _stickLeft = wantLeft;
            DasArr.SetActionHeld(InputSource.GamepadStick, GameInputAction.MoveLeft, wantLeft);
        }

        if (wantRight != _stickRight)
        {
            _stickRight = wantRight;
            DasArr.SetActionHeld(InputSource.GamepadStick, GameInputAction.MoveRight, wantRight);
        }
    }

    private void UpdateStickVertical()
    {
        var wantDown = _stickDown ? _stickY >= StickReleaseDeadzone : _stickY >= StickPressDeadzone;
        if (wantDown != _stickDown)
        {
            _stickDown = wantDown;
            DasArr.SetActionHeld(InputSource.GamepadStick, GameInputAction.SoftDrop, wantDown);
        }

        if (!_stickUpLatched)
        {
            if (_stickY <= -StickPressDeadzone && MathF.Abs(_stickX) < StickHardDropXLimit)
            {
                _stickUpLatched = true;
                DasArr.SetActionHeld(InputSource.GamepadStick, GameInputAction.HardDrop, true);
            }
        }
        else if (_stickY > -StickReleaseDeadzone)
        {
            _stickUpLatched = false;
        }
    }

    private void UpdateTrigger(ref bool latched, float value)
    {
        if (!latched && value >= TriggerPressThreshold)
        {
            latched = true;
            DasArr.SetActionHeld(InputSource.GamepadStick, GameInputAction.Hold, true);
        }
        else if (latched && value < TriggerReleaseThreshold)
        {
            latched = false;
        }
    }

    private void ResetAnalogLatches()
    {
        _stickX = 0f;
        _stickY = 0f;
        _stickLeft = false;
        _stickRight = false;
        _stickDown = false;
        _stickUpLatched = false;
        _triggerLeftLatched = false;
        _triggerRightLatched = false;
    }
}
