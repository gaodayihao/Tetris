using Godot;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

/// <summary>
/// WYSIWYG drag-and-drop overlay allowing players to customize virtual pad scale,
/// left/right pad positions, opponent mini-board size/position, and Hold/score position.
/// </summary>
public sealed partial class LayoutCustomizeOverlay : Control
{
    private enum DragTarget
    {
        None,
        LeftPad,
        RightPad,
        Opponent,
        TopLeft,
    }

    private SettingsData _settings = new();
    private HSlider _padScaleSlider = null!;
    private Label _padScaleVal = null!;
    private HSlider _oppScaleSlider = null!;
    private Label _oppScaleVal = null!;
    private DragTarget _activeDrag = DragTarget.None;
    private Vector2 _dragStartPointer;
    private Vector2 _dragStartOffset;
    private int _dragPointerId = -999;

    public event Action<SettingsData>? SettingsChanged;
    public event Action? Closed;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;

        // Top floating toolbar with large mobile-friendly controls
        var barPanel = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = 18f,
            OffsetRight = -18f,
            OffsetTop = 10f,
            OffsetBottom = 86f,
        };
        barPanel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg with { A = 0.96f }, ThemePalette.BorderAccent, 2, 12));
        AddChild(barPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 18);
        margin.AddThemeConstantOverride("margin_right", 18);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        barPanel.AddChild(margin);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        margin.AddChild(row);

        // Virtual pad scale slider
        (_padScaleSlider, _padScaleVal) = BuildInlineSlider(row, "按键大小", 70, 150, 5, v =>
        {
            _settings.VirtualPadScale = (float)(v / 100.0);
            _padScaleVal.Text = $"{(int)v}%";
            QueueRedraw();
            EmitLiveChange();
        });

        // Opponent view scale slider
        (_oppScaleSlider, _oppScaleVal) = BuildInlineSlider(row, "对手视图", 75, 135, 5, v =>
        {
            _settings.OpponentScale = (float)(v / 100.0);
            _oppScaleVal.Text = $"{(int)v}%";
            QueueRedraw();
            EmitLiveChange();
        });

        var resetBtn = ThemePalette.MakeStyledButton("一键重置默认", ThemePalette.WarnOrange, 18);
        resetBtn.CustomMinimumSize = new Vector2(168f, 50f);
        resetBtn.Pressed += () =>
        {
            _settings.ResetLayoutDefaults();
            SyncSlidersFromSettings();
            QueueRedraw();
            EmitLiveChange();
        };
        row.AddChild(resetBtn);

        var doneBtn = ThemePalette.MakeStyledButton("完成", ThemePalette.CounterCyan, 19);
        doneBtn.CustomMinimumSize = new Vector2(120f, 50f);
        doneBtn.Pressed += () =>
        {
            _activeDrag = DragTarget.None;
            SettingsStore.Save(_settings);
            SettingsChanged?.Invoke(_settings);
            Visible = false;
            Closed?.Invoke();
        };
        row.AddChild(doneBtn);
    }

    public void Open(SettingsData settings)
    {
        _settings = settings;
        _activeDrag = DragTarget.None;
        SyncSlidersFromSettings();
        Visible = true;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed && _activeDrag == DragTarget.None)
            {
                if (TryBeginDrag(touch.Position, touch.Index))
                {
                    AcceptEvent();
                }
            }
            else if (!touch.Pressed && touch.Index == _dragPointerId)
            {
                EndDrag();
                AcceptEvent();
            }
        }
        else if (@event is InputEventScreenDrag drag && drag.Index == _dragPointerId)
        {
            UpdateDrag(drag.Position);
            AcceptEvent();
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Device != -1)
        {
            if (mb.Pressed && _activeDrag == DragTarget.None)
            {
                if (TryBeginDrag(mb.Position, -1))
                {
                    AcceptEvent();
                }
            }
            else if (!mb.Pressed && _dragPointerId == -1)
            {
                EndDrag();
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mm && _dragPointerId == -1 && _activeDrag != DragTarget.None)
        {
            UpdateDrag(mm.Position);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        var size = Size;
        if (size.X <= 1f || size.Y <= 1f)
        {
            return;
        }

        // Dim backdrop
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0.03f, 0.05f, 0.09f, 0.86f), filled: true);

        // Reference central playfield (non-draggable)
        var centerRef = new Rect2((size.X - 540f) * 0.5f, 94f, 540f, Math.Max(220f, size.Y - 118f));
        DrawRect(centerRef, new Color(0.14f, 0.19f, 0.28f, 0.42f), filled: true);
        DrawRect(centerRef, ThemePalette.Border with { A = 0.65f }, filled: false, width: 2f);
        DrawCenteredText(centerRef, "主棋盘安全区\n(固定参考)", 20, ThemePalette.TextMuted with { A = 0.85f });

        // Draggable widgets
        var leftRect = GetLeftPadRect(size);
        var rightRect = GetRightPadRect(size);
        var oppRect = GetOpponentRect(size);
        var holdRect = GetTopLeftRect(size);

        DrawDraggableBlock(leftRect, "左侧方向键\n(拖动移动)", ThemePalette.BorderAccent, _activeDrag == DragTarget.LeftPad, drawPadCross: true);
        DrawDraggableBlock(rightRect, "右侧功能键\n(拖动移动)", ThemePalette.AccentGold, _activeDrag == DragTarget.RightPad, drawPadCross: true);
        DrawDraggableBlock(oppRect, "对手视图 (1v1)\n(拖动移动)", ThemePalette.WarnOrange, _activeDrag == DragTarget.Opponent, drawPadCross: false);
        DrawDraggableBlock(holdRect, "Hold / 分数区\n(拖动移动)", ThemePalette.CounterCyan, _activeDrag == DragTarget.TopLeft, drawPadCross: false);

        // Bottom hint
        var font = ThemeDB.FallbackFont;
        DrawString(
            font,
            new Vector2(0f, size.Y - 16f),
            "直接拖动任意高亮框调整位置 · 上方滑块调整大小 · 实时生效",
            HorizontalAlignment.Center,
            size.X,
            16,
            ThemePalette.TextPrimary with { A = 0.82f });
    }

    private void DrawDraggableBlock(Rect2 rect, string label, Color accent, bool active, bool drawPadCross)
    {
        var fill = active ? accent with { A = 0.34f } : accent with { A = 0.18f };
        var border = active ? Colors.White : accent.Lightened(0.15f);
        DrawRect(rect, fill, filled: true);
        DrawRect(rect, border, filled: false, width: active ? 3.5f : 2.2f);

        if (drawPadCross)
        {
            var unit = (rect.Size.X) / 3.16f;
            var gap = unit * 0.08f;
            var cx = rect.GetCenter().X;
            var cy = rect.GetCenter().Y;
            var cellFill = accent with { A = 0.28f };
            DrawRect(new Rect2(cx - unit * 0.5f, rect.Position.Y, unit, unit), cellFill, filled: true);
            DrawRect(new Rect2(cx - unit * 0.5f, rect.End.Y - unit, unit, unit), cellFill, filled: true);
            DrawRect(new Rect2(rect.Position.X, cy - unit * 0.5f, unit, unit), cellFill, filled: true);
            DrawRect(new Rect2(rect.End.X - unit, cy - unit * 0.5f, unit, unit), cellFill, filled: true);
            _ = gap;
        }

        DrawCenteredText(rect, label, 18, Colors.White);
    }

    private void DrawCenteredText(Rect2 rect, string text, int fontSize, Color color)
    {
        var font = ThemeDB.FallbackFont;
        var lines = text.Split('\n');
        var lineH = fontSize * 1.28f;
        var startY = rect.GetCenter().Y - (lines.Length - 1) * lineH * 0.5f + fontSize * 0.32f;
        for (var i = 0; i < lines.Length; i++)
        {
            DrawString(
                font,
                new Vector2(rect.Position.X + 4f, startY + i * lineH),
                lines[i],
                HorizontalAlignment.Center,
                rect.Size.X - 8f,
                fontSize,
                color);
        }
    }

    private bool TryBeginDrag(Vector2 pos, int pointerId)
    {
        var size = Size;
        if (GetLeftPadRect(size).HasPoint(pos))
        {
            _activeDrag = DragTarget.LeftPad;
            _dragStartOffset = new Vector2(_settings.LeftPadOffsetX, _settings.LeftPadOffsetY);
        }
        else if (GetRightPadRect(size).HasPoint(pos))
        {
            _activeDrag = DragTarget.RightPad;
            _dragStartOffset = new Vector2(_settings.RightPadOffsetX, _settings.RightPadOffsetY);
        }
        else if (GetOpponentRect(size).HasPoint(pos))
        {
            _activeDrag = DragTarget.Opponent;
            _dragStartOffset = new Vector2(_settings.OpponentOffsetX, _settings.OpponentOffsetY);
        }
        else if (GetTopLeftRect(size).HasPoint(pos))
        {
            _activeDrag = DragTarget.TopLeft;
            _dragStartOffset = new Vector2(_settings.TopLeftOffsetX, _settings.TopLeftOffsetY);
        }
        else
        {
            return false;
        }

        _dragPointerId = pointerId;
        _dragStartPointer = pos;
        QueueRedraw();
        return true;
    }

    private void UpdateDrag(Vector2 pos)
    {
        var delta = pos - _dragStartPointer;
        switch (_activeDrag)
        {
            case DragTarget.LeftPad:
                _settings.LeftPadOffsetX = _dragStartOffset.X + delta.X;
                _settings.LeftPadOffsetY = _dragStartOffset.Y + delta.Y;
                break;
            case DragTarget.RightPad:
                _settings.RightPadOffsetX = _dragStartOffset.X + delta.X;
                _settings.RightPadOffsetY = _dragStartOffset.Y + delta.Y;
                break;
            case DragTarget.Opponent:
                _settings.OpponentOffsetX = _dragStartOffset.X + delta.X;
                _settings.OpponentOffsetY = _dragStartOffset.Y + delta.Y;
                break;
            case DragTarget.TopLeft:
                _settings.TopLeftOffsetX = _dragStartOffset.X + delta.X;
                _settings.TopLeftOffsetY = _dragStartOffset.Y + delta.Y;
                break;
        }

        _settings.Clamp();
        QueueRedraw();
        EmitLiveChange();
    }

    private void EndDrag()
    {
        _activeDrag = DragTarget.None;
        _dragPointerId = -999;
        SettingsStore.Save(_settings);
        SettingsChanged?.Invoke(_settings);
        QueueRedraw();
    }

    private void EmitLiveChange()
    {
        SettingsStore.Save(_settings);
        SettingsChanged?.Invoke(_settings);
    }

    private void SyncSlidersFromSettings()
    {
        var padPct = Math.Round(_settings.VirtualPadScale * 100f);
        _padScaleSlider.SetValueNoSignal(padPct);
        _padScaleVal.Text = $"{(int)padPct}%";

        var oppPct = Math.Round(_settings.OpponentScale * 100f);
        _oppScaleSlider.SetValueNoSignal(oppPct);
        _oppScaleVal.Text = $"{(int)oppPct}%";
    }

    private Rect2 GetLeftPadRect(Vector2 size)
    {
        var (baseLeftX, _, baseCenterY, unit, padSpan) = ComputePadMetrics(size);
        var half = padSpan * 0.5f;
        var cx = Math.Clamp(baseLeftX + _settings.LeftPadOffsetX, half + 8f, size.X - half - 8f);
        var cy = Math.Clamp(baseCenterY + _settings.LeftPadOffsetY, half + 92f, size.Y - half - 8f);
        _ = unit;
        return new Rect2(cx - half, cy - half, padSpan, padSpan);
    }

    private Rect2 GetRightPadRect(Vector2 size)
    {
        var (_, baseRightX, baseCenterY, unit, padSpan) = ComputePadMetrics(size);
        var half = padSpan * 0.5f;
        var cx = Math.Clamp(baseRightX + _settings.RightPadOffsetX, half + 8f, size.X - half - 8f);
        var cy = Math.Clamp(baseCenterY + _settings.RightPadOffsetY, half + 92f, size.Y - half - 8f);
        _ = unit;
        return new Rect2(cx - half, cy - half, padSpan, padSpan);
    }

    private Rect2 GetOpponentRect(Vector2 size)
    {
        var scale = Math.Clamp(_settings.OpponentScale, 0.75f, 1.35f);
        var w = 240f * scale;
        var h = 328f * scale;
        var right = Math.Clamp(size.X - 16f + _settings.OpponentOffsetX, w + 8f, size.X - 4f);
        var top = Math.Clamp(94f + _settings.OpponentOffsetY, 90f, size.Y - h - 8f);
        return new Rect2(right - w, top, w, h);
    }

    private Rect2 GetTopLeftRect(Vector2 size)
    {
        const float w = 232f;
        const float h = 216f;
        var left = Math.Clamp(24f + _settings.TopLeftOffsetX, 4f, size.X - w - 8f);
        var top = Math.Clamp(94f + _settings.TopLeftOffsetY, 90f, size.Y - h - 8f);
        return new Rect2(left, top, w, h);
    }

    private (float BaseLeftX, float BaseRightX, float BaseCenterY, float Unit, float PadSpan) ComputePadMetrics(Vector2 size)
    {
        var unit = Math.Clamp(size.Y * 0.128f * _settings.VirtualPadScale, 56f, 138f);
        var gap = MathF.Round(unit * 0.08f);
        var padSpan = unit * 3f + gap * 2f;
        var baseUnit = Math.Clamp(size.Y * 0.128f, 76f, 102f);
        var baseGap = MathF.Round(baseUnit * 0.08f);
        var basePadWidth = baseUnit * 3f + baseGap * 2f;
        var maxSafeMarginX = Math.Max(28f, (size.X - 600f) * 0.5f - basePadWidth);
        var desiredMarginX = Math.Clamp(size.X * 0.085f, 68f, 156f);
        var marginX = Math.Min(desiredMarginX, maxSafeMarginX);
        var marginBottom = Math.Clamp(size.Y * 0.038f, 24f, 34f);

        var baseLeftX = marginX + baseUnit * 1.5f + baseGap;
        var baseRightX = size.X - marginX - baseUnit * 1.5f - baseGap;
        var baseCenterY = size.Y - marginBottom - padSpan * 0.5f;
        return (baseLeftX, baseRightX, baseCenterY, unit, padSpan);
    }

    private static (HSlider Slider, Label ValueLabel) BuildInlineSlider(
        HBoxContainer parent,
        string labelText,
        double min,
        double max,
        double step,
        Action<double> onChanged)
    {
        var lbl = new Label { Text = labelText, VerticalAlignment = VerticalAlignment.Center };
        lbl.AddThemeFontSizeOverride("font_size", 18);
        lbl.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        parent.AddChild(lbl);

        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(120f, 32f),
        };
        slider.ValueChanged += v => onChanged(v);
        parent.AddChild(slider);

        var valLbl = new Label
        {
            CustomMinimumSize = new Vector2(58f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        valLbl.AddThemeFontSizeOverride("font_size", 18);
        valLbl.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        parent.AddChild(valLbl);

        return (slider, valLbl);
    }
}
