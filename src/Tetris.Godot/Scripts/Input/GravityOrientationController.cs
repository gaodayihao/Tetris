using Godot;
using Tetris.Godot.Persistence;

namespace Tetris.Godot.GameInput;

/// <summary>
/// Reads Android gravity/accelerometer sensors and explicitly switches between
/// Landscape and ReverseLandscape even when the OS portrait rotation lock is enabled.
/// Pure Godot API, zero JNI/OpenSSL dependency, 100% NativeAOT-safe.
/// </summary>
public sealed partial class GravityOrientationController : Node
{
    private const float SwitchThresholdX = 5.5f;
    private const float FlatProtectZ = 7.2f;
    private const float MinGravityLen = 4.0f;
    private const float HoldDurationSec = 0.35f;
    private const float AccelSmoothAlpha = 0.18f;

    private static GravityOrientationController? _instance;
    private static bool _enabled = true;

    private bool _isMobile;
    private bool _accelInitialized;
    private Vector3 _smoothedAccel;
    private DisplayServer.ScreenOrientation _currentOrientation = DisplayServer.ScreenOrientation.Landscape;
    private DisplayServer.ScreenOrientation? _candidateOrientation;
    private float _candidateTimer;

    public static void EnsureAttached(SceneTree tree, SettingsData settings)
    {
        ApplySettings(settings);
        if (_instance is not null && GodotObject.IsInstanceValid(_instance))
        {
            return;
        }

        _instance = new GravityOrientationController { Name = "GravityOrientationController" };
        tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
    }

    public static void ApplySettings(SettingsData settings)
    {
        _enabled = settings.AutoRotateLandscape;
        if (!_enabled && _instance is not null && GodotObject.IsInstanceValid(_instance))
        {
            _instance._candidateOrientation = null;
            _instance._candidateTimer = 0f;
        }
    }

    public override void _Ready()
    {
        _instance = this;
        _isMobile = OS.HasFeature("android") || OS.HasFeature("mobile");
        if (!_isMobile)
        {
            SetProcess(false);
            return;
        }

        var initial = DisplayServer.ScreenGetOrientation();
        if (initial is DisplayServer.ScreenOrientation.Landscape or DisplayServer.ScreenOrientation.ReverseLandscape)
        {
            _currentOrientation = initial;
        }
    }

    public override void _ExitTree()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    public override void _Process(double delta)
    {
        if (!_isMobile || !_enabled)
        {
            _candidateOrientation = null;
            _candidateTimer = 0f;
            return;
        }

        var g = Input.GetGravity();
        if (g.LengthSquared() < 0.25f)
        {
            var accel = Input.GetAccelerometer();
            if (!_accelInitialized)
            {
                _smoothedAccel = accel;
                _accelInitialized = true;
            }
            else
            {
                _smoothedAccel = _smoothedAccel.Lerp(accel, AccelSmoothAlpha);
            }

            g = _smoothedAccel;
        }

        // Flat / face-up / face-down protection (tabletop or lying in bed)
        if (g.Length() < MinGravityLen || MathF.Abs(g.Z) > FlatProtectZ)
        {
            _candidateOrientation = null;
            _candidateTimer = 0f;
            return;
        }

        DisplayServer.ScreenOrientation? desired = null;
        if (g.X < -SwitchThresholdX)
        {
            desired = DisplayServer.ScreenOrientation.Landscape;
        }
        else if (g.X > SwitchThresholdX)
        {
            desired = DisplayServer.ScreenOrientation.ReverseLandscape;
        }

        if (desired is null || desired.Value == _currentOrientation)
        {
            _candidateOrientation = null;
            _candidateTimer = 0f;
            return;
        }

        if (_candidateOrientation != desired)
        {
            _candidateOrientation = desired;
            _candidateTimer = 0f;
            return;
        }

        _candidateTimer += (float)delta;
        if (_candidateTimer >= HoldDurationSec)
        {
            _currentOrientation = desired.Value;
            _candidateOrientation = null;
            _candidateTimer = 0f;
            DisplayServer.ScreenSetOrientation(_currentOrientation);
        }
    }
}
