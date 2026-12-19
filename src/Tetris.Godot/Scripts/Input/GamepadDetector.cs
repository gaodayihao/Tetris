using Godot;
using Tetris.Godot.Persistence;

namespace Tetris.Godot.GameInput;

/// <summary>
/// Detects connected gamepads at startup and monitors hot-plug events (R5).
/// Determines whether the on-screen virtual touch pad should be visible.
/// </summary>
public sealed partial class GamepadDetector : Node
{
    public bool HasGamepad { get; private set; }

    public event Action<bool>? GamepadConnectionChanged;

    public override void _Ready()
    {
        HasGamepad = Input.GetConnectedJoypads().Count > 0;
        Input.JoyConnectionChanged += OnJoyConnectionChanged;
    }

    public override void _ExitTree()
    {
        Input.JoyConnectionChanged -= OnJoyConnectionChanged;
    }

    public bool ShouldShowVirtualPad(SettingsData settings)
    {
        if (HasGamepad)
        {
            return false;
        }

        if (settings.ForceShowVirtualPad)
        {
            return true;
        }

        return OS.HasFeature("android") || OS.HasFeature("mobile");
    }

    private void OnJoyConnectionChanged(long device, bool connected)
    {
        _ = device;
        _ = connected;
        var hasNow = Input.GetConnectedJoypads().Count > 0;
        if (hasNow != HasGamepad)
        {
            HasGamepad = hasNow;
            GamepadConnectionChanged?.Invoke(hasNow);
        }
    }
}
