using Godot;
using Tetris.Core.Model;
using Tetris.Godot.Network;

namespace Tetris.Godot.UI;

public static class GameSessionArgs
{
    public static GameMode PendingMode { get; set; } = GameMode.Marathon;
    public static ENetMatchSession? ActiveLanSession { get; private set; }

    public static ENetMatchSession AcquireLanSession(SceneTree tree)
    {
        if (ActiveLanSession is null || !GodotObject.IsInstanceValid(ActiveLanSession))
        {
            ActiveLanSession = new ENetMatchSession { Name = "ENetMatchSession" };
            tree.Root.AddChild(ActiveLanSession);
        }

        return ActiveLanSession;
    }

    public static void DisposeLanSession()
    {
        if (ActiveLanSession is not null && GodotObject.IsInstanceValid(ActiveLanSession))
        {
            ActiveLanSession.CloseSession();
            ActiveLanSession.QueueFree();
        }

        ActiveLanSession = null;
    }
}
