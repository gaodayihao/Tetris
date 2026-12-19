namespace Tetris.Godot.GameInput;

public enum GameInputAction
{
    MoveLeft,
    MoveRight,
    SoftDrop,
    HardDrop,
    RotateCcw,
    RotateCw,
    Rotate180,
    Hold,
    Pause,
    Restart,
}

public enum InputSource
{
    Keyboard = 0,
    GamepadDpad = 1,
    GamepadStick = 2,
    VirtualPad = 3,
}
