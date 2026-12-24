using Godot;
using Tetris.Core.Model;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.GameInput;

/// <summary>
/// Landscape 16:9 multi-touch virtual control overlay (R6).
/// Left: 4-way D-pad (Left/Right/Down=SoftDrop/Up=HardDrop).
/// Right: 4 action buttons (CCW/CW/180°/Hold).
/// Tracks independent touch pointer IDs so left and right thumbs operate concurrently.
/// </summary>
public sealed partial class VirtualPad : Control
{
    private const float HitPadding = 10f;
    private const int MouseDebugPointerId = -1;

    private readonly struct PadButtonDef
    {
        public readonly GameInputAction Action;
        public readonly string PrimaryLabel;
        public readonly string SubLabel;
        public readonly Color Accent;
        public readonly bool IsDpad;
        public readonly Rect2 Rect;

        public PadButtonDef(GameInputAction action, string primaryLabel, string subLabel, Color accent, bool isDpad, Rect2 rect)
        {
            Action = action;
            PrimaryLabel = primaryLabel;
            SubLabel = subLabel;
            Accent = accent;
            IsDpad = isDpad;
            Rect = rect;
        }
    }

    private readonly Dictionary<int, GameInputAction> _activePointers = new();
    private readonly Dictionary<GameInputAction, int> _actionRefCount = new();
    private PadButtonDef[] _buttons = [];
    private Vector2 _lastLayoutSize;
    private float _padScale = 1.0f;
    private Vector2 _leftOffset;
    private Vector2 _rightOffset;
    private bool _hasSeenRealTouch;
    private bool _inputEnabled = true;
    private GameInputAction? _demoHighlight;

    public void SetDemoHighlight(GameInputAction? action)
    {
        if (_demoHighlight == action)
        {
            return;
        }

        _demoHighlight = action;
        QueueRedraw();
    }

    public void ApplySettings(SettingsData settings)
    {
        _padScale = Math.Clamp(settings.VirtualPadScale, 0.70f, 1.50f);
        _leftOffset = new Vector2(settings.LeftPadOffsetX, settings.LeftPadOffsetY);
        _rightOffset = new Vector2(settings.RightPadOffsetX, settings.RightPadOffsetY);
        _lastLayoutSize = Vector2.Zero;
        EnsureLayout();
        QueueRedraw();
    }

    public bool InputEnabled
    {
        get => _inputEnabled;
        set
        {
            if (_inputEnabled == value)
            {
                return;
            }

            _inputEnabled = value;
            if (!value)
            {
                ResetTouches();
            }
        }
    }

    public event Action<GameInputAction, bool>? ActionStateChanged;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        EnsureLayout();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
        {
            _lastLayoutSize = Vector2.Zero;
            EnsureLayout();
            QueueRedraw();
        }
        else if (what == NotificationVisibilityChanged && !Visible)
        {
            ResetTouches();
        }
    }

    public void ResetTouches()
    {
        if (_activePointers.Count == 0 && _actionRefCount.Count == 0)
        {
            return;
        }

        _activePointers.Clear();
        var activeActions = new List<GameInputAction>();
        foreach (var kv in _actionRefCount)
        {
            if (kv.Value > 0)
            {
                activeActions.Add(kv.Key);
            }
        }

        _actionRefCount.Clear();
        foreach (var action in activeActions)
        {
            ActionStateChanged?.Invoke(action, false);
        }

        QueueRedraw();
    }

    public override void _Input(InputEvent @event)
    {
        if (!Visible || !_inputEnabled)
        {
            return;
        }

        EnsureLayout();

        if (@event is InputEventScreenTouch touch)
        {
            _hasSeenRealTouch = true;
            if (touch.Pressed)
            {
                if (TryHitButton(touch.Position, allowAll: true, out var btn))
                {
                    SetPointerAction(touch.Index, btn.Action);
                    GetViewport().SetInputAsHandled();
                }
            }
            else if (ReleasePointer(touch.Index))
            {
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (@event is InputEventScreenDrag drag)
        {
            _hasSeenRealTouch = true;
            if (_activePointers.TryGetValue(drag.Index, out var current))
            {
                HandlePointerDrag(drag.Index, current, drag.Position);
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        // PC debug fallback only (never active on Android/mobile or after real touch, and ignores emulated touch Device == -1)
        if (_hasSeenRealTouch || OS.HasFeature("android") || OS.HasFeature("mobile"))
        {
            return;
        }

        if (@event is InputEventMouseButton mouseBtn && mouseBtn.ButtonIndex == MouseButton.Left && mouseBtn.Device != -1)
        {
            if (mouseBtn.Pressed)
            {
                if (TryHitButton(mouseBtn.Position, allowAll: true, out var btn))
                {
                    SetPointerAction(MouseDebugPointerId, btn.Action);
                    GetViewport().SetInputAsHandled();
                }
            }
            else if (ReleasePointer(MouseDebugPointerId))
            {
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseMotion motion && motion.Device != -1)
        {
            if (_activePointers.TryGetValue(MouseDebugPointerId, out var current))
            {
                HandlePointerDrag(MouseDebugPointerId, current, motion.Position);
            }
        }
    }

    public override void _Draw()
    {
        EnsureLayout();
        var font = ArcadeTheme.GetUiFont();

        for (var i = 0; i < _buttons.Length; i++)
        {
            var btn = _buttons[i];
            var pressed = IsActionPressed(btn.Action) || (_demoHighlight.HasValue && _demoHighlight.Value == btn.Action);
            DrawVirtualButton(font, btn, pressed);
        }
    }

    private static string GetPadCapKey(GameInputAction action) => action switch
    {
        GameInputAction.HardDrop => "orange",
        GameInputAction.Rotate180 => "purple",
        GameInputAction.RotateCw => "orange",
        GameInputAction.RotateCcw => "pink",
        _ => "cyan",
    };

    private void DrawVirtualButton(Font font, in PadButtonDef btn, bool pressed)
    {
        var rect = btn.Rect;
        var drawRect = pressed ? rect.Grow(-3f) : rect;
        var capTex = ArcadeTheme.GetPadCapTexture(GetPadCapKey(btn.Action));

        if (capTex is not null)
        {
            if (pressed)
            {
                var glowStyle = new StyleBoxFlat
                {
                    BgColor = Colors.Transparent,
                    BorderColor = btn.Accent.Lightened(0.25f) with { A = 0.88f },
                    BorderWidthLeft = 3,
                    BorderWidthRight = 3,
                    BorderWidthTop = 3,
                    BorderWidthBottom = 3,
                    CornerRadiusTopLeft = 24,
                    CornerRadiusTopRight = 24,
                    CornerRadiusBottomLeft = 24,
                    CornerRadiusBottomRight = 24,
                    ShadowColor = btn.Accent with { A = 0.52f },
                    ShadowSize = 10,
                };
                DrawStyleBox(glowStyle, drawRect.Grow(2f));
            }

            var tint = pressed
                ? new Color(1.12f, 1.12f, 1.12f, 0.98f)
                : new Color(1f, 1f, 1f, 0.78f);
            DrawTextureRect(capTex, drawRect, false, tint);
        }
        else
        {
            var radius = 14;
            var fill = pressed
                ? btn.Accent with { A = 0.42f }
                : new Color(0.08f, 0.11f, 0.17f, 0.56f);
            var border = pressed
                ? btn.Accent.Lightened(0.25f) with { A = 0.96f }
                : btn.Accent with { A = 0.55f };

            var style = new StyleBoxFlat
            {
                BgColor = fill,
                BorderColor = border,
                BorderWidthLeft = pressed ? 3 : 2,
                BorderWidthRight = pressed ? 3 : 2,
                BorderWidthTop = pressed ? 3 : 2,
                BorderWidthBottom = pressed ? 3 : 2,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ShadowColor = pressed ? btn.Accent with { A = 0.45f } : new Color(0f, 0f, 0f, 0.28f),
                ShadowSize = pressed ? 8 : 3,
            };

            DrawStyleBox(style, drawRect);
        }

        if (!btn.IsDpad)
        {
            // Dark shadow pass first for crisp legibility over bright candy jelly caps
            DrawActionIcon(btn, pressed, drawRect.GetCenter() + new Vector2(1.5f, 2.0f), new Color(0.05f, 0.06f, 0.18f, 0.78f), extraStroke: 2.2f);
            DrawActionIcon(btn, pressed, drawRect.GetCenter(), pressed ? Colors.White : new Color(0.98f, 0.99f, 1f, 0.96f), extraStroke: 0f);
            return;
        }

        var hasSub = !string.IsNullOrEmpty(btn.SubLabel);
        var primarySize = hasSub ? (int)MathF.Round(drawRect.Size.Y * 0.29f) : (int)MathF.Round(drawRect.Size.Y * 0.32f);
        var textColor = pressed ? Colors.White : Colors.White with { A = 0.95f };
        var outlineCol = Color.Color8(14, 18, 48, 225);

        var primaryBaselineY = hasSub
            ? drawRect.Position.Y + drawRect.Size.Y * 0.49f
            : drawRect.Position.Y + drawRect.Size.Y * 0.50f + primarySize * 0.34f;
        var primaryPos = new Vector2(drawRect.Position.X, primaryBaselineY);
        DrawStringOutline(font, primaryPos, btn.PrimaryLabel, HorizontalAlignment.Center, drawRect.Size.X, primarySize, 4, outlineCol);
        DrawString(font, primaryPos, btn.PrimaryLabel, HorizontalAlignment.Center, drawRect.Size.X, primarySize, textColor);

        if (hasSub)
        {
            var subSize = Math.Max(11, (int)MathF.Round(drawRect.Size.Y * 0.17f));
            var subColor = pressed ? Color.Color8(255, 246, 190) : Colors.White with { A = 0.92f };
            var subPos = new Vector2(drawRect.Position.X, drawRect.Position.Y + drawRect.Size.Y * 0.77f);
            DrawStringOutline(font, subPos, btn.SubLabel, HorizontalAlignment.Center, drawRect.Size.X, subSize, 3, outlineCol);
            DrawString(font, subPos, btn.SubLabel, HorizontalAlignment.Center, drawRect.Size.X, subSize, subColor);
        }
    }

    private void DrawActionIcon(in PadButtonDef btn, bool pressed, Vector2 center, Color color, float extraStroke)
    {
        var r = (pressed ? btn.Rect.Size.Y - 6f : btn.Rect.Size.Y) * 0.24f;
        var stroke = Math.Max(2.6f, btn.Rect.Size.Y * 0.048f) + extraStroke;
        var arrowSize = r * 0.46f + extraStroke * 0.45f;

        switch (btn.Action)
        {
            case GameInputAction.Hold:
            {
                // Swap / Hold double horizontal arrows (→ over ←)
                var dy = r * 0.46f;
                var halfW = r * 0.92f;
                var topY = center.Y - dy;
                var botY = center.Y + dy;

                DrawLine(new Vector2(center.X - halfW, topY), new Vector2(center.X + halfW - arrowSize * 0.45f, topY), color, stroke, antialiased: true);
                DrawArrowHead(new Vector2(center.X + halfW, topY), Vector2.Right, arrowSize, color);

                DrawLine(new Vector2(center.X + halfW, botY), new Vector2(center.X - halfW + arrowSize * 0.45f, botY), color, stroke, antialiased: true);
                DrawArrowHead(new Vector2(center.X - halfW, botY), Vector2.Left, arrowSize, color);
                break;
            }
            case GameInputAction.Rotate180:
            {
                // Dual symmetric 135° curved arrows forming a 180° flip ring
                var topStart = Mathf.DegToRad(-155f);
                var topEnd = Mathf.DegToRad(-20f);
                DrawArc(center, r, topStart, topEnd, 20, color, stroke, antialiased: true);
                var topTip = center + new Vector2(MathF.Cos(topEnd), MathF.Sin(topEnd)) * r;
                var topDir = new Vector2(-MathF.Sin(topEnd), MathF.Cos(topEnd));
                DrawArrowHead(topTip + topDir * (arrowSize * 0.28f), topDir, arrowSize * 0.92f, color);

                var botStart = Mathf.DegToRad(25f);
                var botEnd = Mathf.DegToRad(160f);
                DrawArc(center, r, botStart, botEnd, 20, color, stroke, antialiased: true);
                var botTip = center + new Vector2(MathF.Cos(botEnd), MathF.Sin(botEnd)) * r;
                var botDir = new Vector2(-MathF.Sin(botEnd), MathF.Cos(botEnd));
                DrawArrowHead(botTip + botDir * (arrowSize * 0.28f), botDir, arrowSize * 0.92f, color);
                break;
            }
            case GameInputAction.RotateCw:
            {
                // Clockwise ~260° arc with solid arrowhead at end
                var start = Mathf.DegToRad(140f);
                var end = Mathf.DegToRad(400f);
                DrawArc(center, r, start, end, 32, color, stroke, antialiased: true);
                var tip = center + new Vector2(MathF.Cos(end), MathF.Sin(end)) * r;
                var dir = new Vector2(-MathF.Sin(end), MathF.Cos(end));
                DrawArrowHead(tip + dir * (arrowSize * 0.30f), dir, arrowSize, color);
                break;
            }
            case GameInputAction.RotateCcw:
            {
                // Counter-clockwise ~260° arc (mirrored RotateCw) with solid arrowhead at end
                var start = Mathf.DegToRad(40f);
                var end = Mathf.DegToRad(-220f);
                DrawArc(center, r, end, start, 32, color, stroke, antialiased: true);
                var tip = center + new Vector2(MathF.Cos(end), MathF.Sin(end)) * r;
                var dir = new Vector2(MathF.Sin(end), -MathF.Cos(end));
                DrawArrowHead(tip + dir * (arrowSize * 0.30f), dir, arrowSize, color);
                break;
            }
        }
    }

    private void DrawArrowHead(Vector2 tip, Vector2 unitDir, float size, Color color)
    {
        var dir = unitDir.Normalized();
        var perp = new Vector2(-dir.Y, dir.X);
        var halfBase = size * 0.62f;
        var baseCenter = tip - dir * size;
        Vector2[] pts =
        [
            tip,
            baseCenter + perp * halfBase,
            baseCenter - perp * halfBase,
        ];
        DrawPolygon(pts, [color]);
    }

    private void HandlePointerDrag(int pointerId, GameInputAction current, Vector2 pos)
    {
        if (current is GameInputAction.MoveLeft or GameInputAction.MoveRight or GameInputAction.SoftDrop)
        {
            // Allow smooth thumb sliding between Left/Right/SoftDrop, never slide-trigger HardDrop
            if (TryHitButton(pos, allowAll: false, out var btn)
                && btn.IsDpad
                && btn.Action != GameInputAction.HardDrop)
            {
                if (btn.Action != current)
                {
                    SetPointerAction(pointerId, btn.Action);
                }
            }
            else if (!IsWithinButton(current, pos))
            {
                ReleasePointer(pointerId);
            }

            return;
        }

        // Action buttons & HardDrop release if finger drags outside their padded hit rect
        if (!IsWithinButton(current, pos))
        {
            ReleasePointer(pointerId);
        }
    }

    private void SetPointerAction(int pointerId, GameInputAction newAction)
    {
        if (_activePointers.TryGetValue(pointerId, out var prevAction))
        {
            if (prevAction == newAction)
            {
                return;
            }

            DecrementAction(prevAction);
        }

        _activePointers[pointerId] = newAction;
        IncrementAction(newAction);
        QueueRedraw();
    }

    private bool ReleasePointer(int pointerId)
    {
        if (!_activePointers.Remove(pointerId, out var prevAction))
        {
            return false;
        }

        DecrementAction(prevAction);
        QueueRedraw();
        return true;
    }

    private void IncrementAction(GameInputAction action)
    {
        _actionRefCount.TryGetValue(action, out var count);
        _actionRefCount[action] = count + 1;
        if (count == 0)
        {
            ActionStateChanged?.Invoke(action, true);
        }
    }

    private void DecrementAction(GameInputAction action)
    {
        if (!_actionRefCount.TryGetValue(action, out var count) || count <= 0)
        {
            return;
        }

        count--;
        if (count == 0)
        {
            _actionRefCount.Remove(action);
            ActionStateChanged?.Invoke(action, false);
        }
        else
        {
            _actionRefCount[action] = count;
        }
    }

    private bool IsActionPressed(GameInputAction action)
        => _actionRefCount.TryGetValue(action, out var count) && count > 0;

    private bool TryHitButton(Vector2 pos, bool allowAll, out PadButtonDef hit)
    {
        var found = false;
        var bestDistSq = float.MaxValue;
        hit = default;

        for (var i = 0; i < _buttons.Length; i++)
        {
            var btn = _buttons[i];
            if (!allowAll && !btn.IsDpad)
            {
                continue;
            }

            if (btn.Rect.Grow(HitPadding).HasPoint(pos))
            {
                var distSq = btn.Rect.GetCenter().DistanceSquaredTo(pos);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    hit = btn;
                    found = true;
                }
            }
        }

        return found;
    }

    private bool IsWithinButton(GameInputAction action, Vector2 pos)
    {
        for (var i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i].Action == action)
            {
                return _buttons[i].Rect.Grow(HitPadding).HasPoint(pos);
            }
        }

        return false;
    }

    private void EnsureLayout()
    {
        var size = Size;
        if (size.X <= 1f || size.Y <= 1f)
        {
            size = GetViewportRect().Size;
        }

        if (_buttons.Length == 8 && (size - _lastLayoutSize).LengthSquared() < 0.25f)
        {
            return;
        }

        _lastLayoutSize = size;

        var unit = Math.Clamp(size.Y * 0.128f * _padScale, 56f, 138f);
        var gap = MathF.Round(unit * 0.08f);
        var padWidth = unit * 3f + gap * 2f;
        var padHeight = unit * 3f + gap * 2f;
        var baseUnit = Math.Clamp(size.Y * 0.128f, 76f, 102f);
        var baseGap = MathF.Round(baseUnit * 0.08f);
        var basePadWidth = baseUnit * 3f + baseGap * 2f;
        var maxSafeMarginX = Math.Max(28f, (size.X - 600f) * 0.5f - basePadWidth);
        var desiredMarginX = Math.Clamp(size.X * 0.085f, 68f, 156f);
        var marginX = Math.Min(desiredMarginX, maxSafeMarginX);
        var marginBottom = Math.Clamp(size.Y * 0.038f, 24f, 34f);

        var halfW = padWidth * 0.5f;
        var halfH = padHeight * 0.5f;
        var baseCenterY = size.Y - marginBottom - halfH;

        // Left 4-way D-pad (cross layout in bottom-left thumb zone + user offset clamped inside viewport)
        var baseLeftCenterX = marginX + baseUnit * 1.5f + baseGap;
        var leftCenterX = Math.Clamp(baseLeftCenterX + _leftOffset.X, halfW + 8f, size.X - halfW - 8f);
        var leftCenterY = Math.Clamp(baseCenterY + _leftOffset.Y, halfH + 56f, size.Y - halfH - 8f);
        var leftTopY = leftCenterY - halfH;
        var leftMidY = leftCenterY - unit * 0.5f;
        var leftBotY = leftCenterY + halfH - unit;

        var dpadUp = new Rect2(leftCenterX - unit * 0.5f, leftTopY, unit, unit);
        var dpadDown = new Rect2(leftCenterX - unit * 0.5f, leftBotY, unit, unit);
        var dpadLeft = new Rect2(leftCenterX - unit * 1.5f - gap, leftMidY, unit, unit);
        var dpadRight = new Rect2(leftCenterX + unit * 0.5f + gap, leftMidY, unit, unit);

        // Right 4 action buttons (diamond layout, pure vector icons without text + user offset clamped inside viewport)
        var baseRightCenterX = size.X - marginX - baseUnit * 1.5f - baseGap;
        var rightCenterX = Math.Clamp(baseRightCenterX + _rightOffset.X, halfW + 8f, size.X - halfW - 8f);
        var rightCenterY = Math.Clamp(baseCenterY + _rightOffset.Y, halfH + 56f, size.Y - halfH - 8f);
        var rightTopY = rightCenterY - halfH;
        var rightMidY = rightCenterY - unit * 0.5f;
        var rightBotY = rightCenterY + halfH - unit;

        var actTop = new Rect2(rightCenterX - unit * 0.5f, rightTopY, unit, unit);
        var actBottom = new Rect2(rightCenterX - unit * 0.5f, rightBotY, unit, unit);
        var actLeft = new Rect2(rightCenterX - unit * 1.5f - gap, rightMidY, unit, unit);
        var actRight = new Rect2(rightCenterX + unit * 0.5f + gap, rightMidY, unit, unit);

        var moveColor = ThemePalette.BorderAccent;
        _buttons =
        [
            new PadButtonDef(GameInputAction.HardDrop, "▲", "HD", ThemePalette.WarnOrange, true, dpadUp),
            new PadButtonDef(GameInputAction.SoftDrop, "▼", "SD", ThemePalette.CounterCyan, true, dpadDown),
            new PadButtonDef(GameInputAction.MoveLeft, "◀", "", moveColor, true, dpadLeft),
            new PadButtonDef(GameInputAction.MoveRight, "▶", "", moveColor, true, dpadRight),

            new PadButtonDef(GameInputAction.Hold, "", "", ThemePalette.WarnYellow, false, actTop),
            new PadButtonDef(GameInputAction.Rotate180, "", "", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.2f), false, actLeft),
            new PadButtonDef(GameInputAction.RotateCw, "", "", ThemePalette.AccentGold, false, actRight),
            new PadButtonDef(GameInputAction.RotateCcw, "", "", ThemePalette.CounterCyan, false, actBottom),
        ];
    }
}
