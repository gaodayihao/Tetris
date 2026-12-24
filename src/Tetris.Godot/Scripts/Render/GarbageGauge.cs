using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;

namespace Tetris.Godot.Render;

/// <summary>
/// Vertical incoming garbage gauge (R12) showing queued batches, 8-line cap marker,
/// numeric total, and hooks for counter/incoming visual flashes (R14).
/// </summary>
public sealed partial class GarbageGauge : Control
{
    private const int DisplayMaxLines = 16;

    private readonly List<GarbageBatch> _batches = new();
    private int _totalLines;
    private float _animTime;
    private float _counterFlashTimer;
    private float _incomingFlashTimer;
    private string _flashText = string.Empty;

    public void UpdateFromQueue(GarbageQueue queue)
    {
        _batches.Clear();
        foreach (var b in queue.Batches)
        {
            _batches.Add(b);
        }

        _totalLines = queue.TotalLines;
        QueueRedraw();
    }

    public void SetTotalForRemote(int totalLines)
    {
        _batches.Clear();
        if (totalLines > 0)
        {
            _batches.Add(new GarbageBatch(totalLines, 0));
        }

        _totalLines = totalLines;
        QueueRedraw();
    }

    public void TriggerCounterFlash(int cancelledLines)
    {
        _counterFlashTimer = 0.42f;
        _flashText = $"-{cancelledLines}";
    }

    public void TriggerIncomingFlash()
    {
        _incomingFlashTimer = 0.30f;
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _animTime += dt;

        if (_counterFlashTimer > 0f)
        {
            _counterFlashTimer = Math.Max(0f, _counterFlashTimer - dt);
        }

        if (_incomingFlashTimer > 0f)
        {
            _incomingFlashTimer = Math.Max(0f, _incomingFlashTimer - dt);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        const float topLabelSpace = 28f;
        var gaugeRect = new Rect2(new Vector2(6f, topLabelSpace), new Vector2(Math.Max(14f, Size.X - 12f), Math.Max(80f, Size.Y - topLabelSpace - 8f)));

        DrawRect(gaugeRect, Color.Color8(10, 14, 30, 224), filled: true);

        // Numeric badge at top
        var font = ArcadeTheme.GetUiFont();
        var label = _totalLines > 0 ? $"+{_totalLines}" : "0";
        var labelColor = _totalLines >= 8
            ? ThemePalette.DangerRed
            : _totalLines >= 4
                ? ThemePalette.WarnOrange
                : _totalLines > 0
                    ? ThemePalette.WarnYellow
                    : ThemePalette.TextMuted;
        var lSize = font.GetStringSize(label, HorizontalAlignment.Center, -1, 17);
        var lPos = new Vector2((Size.X - lSize.X) * 0.5f, 20f);
        DrawStringOutline(font, lPos, label, HorizontalAlignment.Left, -1, 17, 3, Color.Color8(14, 18, 48, 235));
        DrawString(font, lPos, label, HorizontalAlignment.Left, -1, 17, labelColor);

        // Stacked batches bottom-up
        var unitH = gaugeRect.Size.Y / DisplayMaxLines;
        var cumLines = 0;

        foreach (var batch in _batches)
        {
            var startLine = cumLines;
            var endLine = Math.Min(DisplayMaxLines, cumLines + batch.Lines);
            cumLines += batch.Lines;
            if (startLine >= DisplayMaxLines)
            {
                break;
            }

            var barColor = cumLines >= 8
                ? ThemePalette.DangerRed with { A = 0.72f + 0.28f * MathF.Sin(_animTime * 11f) }
                : cumLines >= 4
                    ? ThemePalette.WarnOrange
                    : ThemePalette.WarnYellow;

            var yTop = gaugeRect.End.Y - endLine * unitH;
            var h = Math.Max(2f, (endLine - startLine) * unitH - 2f);
            DrawRect(new Rect2(gaugeRect.Position.X + 2f, yTop + 1f, gaugeRect.Size.X - 4f, h), barColor, filled: true);
        }

        // Horizontal 8-line single-lock rise cap divider
        var capY = gaugeRect.End.Y - GarbageQueue.MaxRisePerLock * unitH;
        DrawLine(new Vector2(gaugeRect.Position.X - 2f, capY), new Vector2(gaugeRect.End.X + 2f, capY), ThemePalette.TextPrimary with { A = 0.65f }, 2f);

        // Incoming hit red flash border
        if (_incomingFlashTimer > 0f)
        {
            var a = _incomingFlashTimer / 0.30f;
            DrawRect(gaugeRect.Grow(2f), ThemePalette.DangerRed with { A = a }, filled: false, width: 3f);
        }

        // Counter cyan shield flash
        if (_counterFlashTimer > 0f)
        {
            var a = _counterFlashTimer / 0.42f;
            DrawRect(gaugeRect.Grow(3f), ThemePalette.CounterCyan with { A = a * 0.45f }, filled: true);
            DrawRect(gaugeRect.Grow(3f), ThemePalette.CounterCyan with { A = a }, filled: false, width: 3f);
            var fSize = font.GetStringSize(_flashText, HorizontalAlignment.Center, -1, 16);
            var fPos = new Vector2((Size.X - fSize.X) * 0.5f, gaugeRect.Position.Y + 26f - (1f - a) * 20f);
            DrawStringOutline(font, fPos, _flashText, HorizontalAlignment.Left, -1, 16, 4, Color.Color8(12, 16, 42, (byte)(a * 240)));
            DrawString(font, fPos, _flashText, HorizontalAlignment.Left, -1, 16, ThemePalette.CounterCyan with { A = a });
        }

        DrawRect(gaugeRect, ThemePalette.BorderAccent with { A = 0.65f }, filled: false, width: 1.6f);
    }
}
