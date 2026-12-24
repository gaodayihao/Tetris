using Godot;
using Tetris.Core;

namespace Tetris.Godot;

public partial class Startup : Control
{
    private bool _isSmoke;
    private int _smokeFrames;

    public override void _Ready()
    {
        _ = CoreInfo.EngineName;
        GD.Print($"TETRIS CORE OK version={CoreInfo.ProtocolVersion}");

        _isSmoke = HasFlag("--smoke");
        if (_isSmoke)
        {
            GD.Print("M1 SMOKE OK");
        }
        else if (HasFlag("--e2e-tspin"))
        {
            GD.Print("E2E T-SPIN START");
            var runner = new Testing.TSpinE2ERunner { Name = "TSpinE2ERunner" };
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, runner);
        }
        else
        {
            GameInput.GravityOrientationController.EnsureAttached(GetTree(), Persistence.SettingsStore.Load());
            GD.Print("TETRIS READY");
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Scenes/MainMenu.tscn");
        }
    }

    public override void _Process(double delta)
    {
        if (!_isSmoke)
        {
            return;
        }

        _smokeFrames++;
        if (_smokeFrames >= 2)
        {
            GetTree().Quit(0);
        }
    }

    private static bool HasFlag(string flag)
    {
        foreach (var arg in OS.GetCmdlineArgs())
        {
            if (string.Equals(arg, flag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (string.Equals(arg, flag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
