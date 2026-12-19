using Godot;
using Tetris.Core.Protocol;

namespace Tetris.Godot.Render;

/// <summary>
/// Full-screen procedural FX overlay for 1v1 combat feedback (R14):
/// - Arcing energy projectiles from local board to opponent mini-board on outgoing attack
/// - Cyan shield burst + "-N 抵消" callout on garbage countering
/// - Red pulse + "+N 来袭" warning on incoming garbage attack
/// </summary>
public sealed partial class AttackFxOverlay : Control
{
    private sealed class Projectile
    {
        public Vector2 Start;
        public Vector2 Control;
        public Vector2 End;
        public Color Color;
        public float Radius;
        public float Elapsed;
        public float Duration;
        public Action? OnArrive;
    }

    private sealed class RingBurst
    {
        public Vector2 Center;
        public Color Color;
        public string Label = string.Empty;
        public float Elapsed;
        public float Duration;
        public float MaxRadius;
    }

    private readonly List<Projectile> _projectiles = new();
    private readonly List<RingBurst> _bursts = new();

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void SpawnOutgoingAttack(
        Vector2 fromGlobal,
        Vector2 toGlobal,
        int lines,
        AttackReasonCode reason,
        Action? onArrive = null)
    {
        var origin = GlobalPosition;
        var p0 = fromGlobal - origin;
        var p2 = toGlobal - origin;
        var highTier = lines >= 4 || reason is AttackReasonCode.TSpin or AttackReasonCode.PerfectClear;
        var color = highTier
            ? new Color(0.92f, 0.45f, 1.0f, 1f) // purple-gold high energy
            : new Color(0.28f, 0.92f, 1.0f, 1f); // cyan-gold standard energy

        var count = Math.Clamp(lines, 1, 4);
        var mid = (p0 + p2) * 0.5f;
        for (var i = 0; i < count; i++)
        {
            var arcLift = -70f - i * 24f;
            var p1 = new Vector2(mid.X, Math.Min(p0.Y, p2.Y) + arcLift);
            _projectiles.Add(new Projectile
            {
                Start = p0 + new Vector2(0f, (i - 1) * 8f),
                Control = p1,
                End = p2,
                Color = i % 2 == 1 ? ThemePalette.AccentGold : color,
                Radius = highTier ? 8.5f : 6.5f,
                Elapsed = -i * 0.045f,
                Duration = 0.36f,
                OnArrive = i == 0 ? onArrive : null,
            });
        }

        QueueRedraw();
    }

    public void SpawnCounterShield(Vector2 gaugeGlobalPos, int cancelledLines)
    {
        _bursts.Add(new RingBurst
        {
            Center = gaugeGlobalPos - GlobalPosition,
            Color = ThemePalette.CounterCyan,
            Label = $"-{cancelledLines} 抵消",
            Duration = 0.72f,
            MaxRadius = 64f,
        });
        QueueRedraw();
    }

    public void SpawnIncomingPulse(Vector2 gaugeGlobalPos, int incomingLines)
    {
        _bursts.Add(new RingBurst
        {
            Center = gaugeGlobalPos - GlobalPosition,
            Color = ThemePalette.DangerRed,
            Label = $"+{incomingLines} 来袭",
            Duration = 0.78f,
            MaxRadius = 56f,
        });
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_projectiles.Count == 0 && _bursts.Count == 0)
        {
            return;
        }

        var dt = (float)delta;
        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            var proj = _projectiles[i];
            proj.Elapsed += dt;
            if (proj.Elapsed >= proj.Duration)
            {
                proj.OnArrive?.Invoke();
                _projectiles.RemoveAt(i);
            }
        }

        for (var i = _bursts.Count - 1; i >= 0; i--)
        {
            var b = _bursts[i];
            b.Elapsed += dt;
            if (b.Elapsed >= b.Duration)
            {
                _bursts.RemoveAt(i);
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;

        for (var i = 0; i < _projectiles.Count; i++)
        {
            var p = _projectiles[i];
            if (p.Elapsed < 0f)
            {
                continue;
            }

            var t = Math.Clamp(p.Elapsed / p.Duration, 0f, 1f);
            var pos = EvalQuadraticBezier(p.Start, p.Control, p.End, t);

            // Soft tail trail
            for (var s = 1; s <= 4; s++)
            {
                var tt = Math.Max(0f, t - s * 0.06f);
                var tp = EvalQuadraticBezier(p.Start, p.Control, p.End, tt);
                var ta = (1f - s * 0.22f) * 0.45f;
                DrawCircle(tp, p.Radius * (1f - s * 0.14f), p.Color with { A = ta });
            }

            // Core orb + white glow
            DrawCircle(pos, p.Radius * 1.45f, p.Color with { A = 0.28f });
            DrawCircle(pos, p.Radius, p.Color);
            DrawCircle(pos, p.Radius * 0.45f, Colors.White);
        }

        for (var i = 0; i < _bursts.Count; i++)
        {
            var b = _bursts[i];
            var t = Math.Clamp(b.Elapsed / b.Duration, 0f, 1f);
            var eased = 1f - MathF.Pow(1f - t, 2.2f);
            var radius = 14f + b.MaxRadius * eased;
            var alpha = (1f - t) * 0.92f;

            DrawArc(b.Center, radius, 0f, MathF.Tau, 32, b.Color with { A = alpha }, 4.5f * (1f - t * 0.5f), antialiased: true);
            DrawCircle(b.Center, radius * 0.45f, b.Color with { A = alpha * 0.22f });

            if (!string.IsNullOrEmpty(b.Label))
            {
                var textPos = new Vector2(b.Center.X - 60f, b.Center.Y - 18f - eased * 42f);
                DrawString(
                    font,
                    textPos,
                    b.Label,
                    HorizontalAlignment.Center,
                    120f,
                    18,
                    b.Color.Lightened(0.25f) with { A = alpha });
            }
        }
    }

    private static Vector2 EvalQuadraticBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        var inv = 1f - t;
        return inv * inv * p0 + 2f * inv * t * p1 + t * t * p2;
    }
}
