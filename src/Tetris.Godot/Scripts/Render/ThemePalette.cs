using Godot;
using Tetris.Core.Model;

namespace Tetris.Godot.Render;

public static class ThemePalette
{
    public static readonly Color Background = Color.Color8(13, 17, 36);
    public static readonly Color PanelBg = Color.Color8(22, 29, 64, 230);
    public static readonly Color PanelBgDark = Color.Color8(12, 16, 36, 232);
    public static readonly Color Border = Color.Color8(74, 110, 178);
    public static readonly Color BorderAccent = Color.Color8(62, 212, 255);
    public static readonly Color GridLine = Color.Color8(40, 52, 92, 125);
    public static readonly Color SpawnZoneBg = Color.Color8(16, 22, 48, 172);
    public static readonly Color TextPrimary = Color.Color8(245, 248, 255);
    public static readonly Color TextMuted = Color.Color8(168, 184, 218);
    public static readonly Color DangerRed = Color.Color8(255, 68, 96);
    public static readonly Color WarnOrange = Color.Color8(255, 158, 48);
    public static readonly Color WarnYellow = Color.Color8(255, 220, 68);
    public static readonly Color CounterCyan = Color.Color8(72, 238, 255);
    public static readonly Color AccentGold = Color.Color8(255, 214, 72);

    public static Color GetPieceColor(PieceType type) => type switch
    {
        PieceType.I => Color.Color8(0, 224, 245),
        PieceType.O => Color.Color8(250, 214, 52),
        PieceType.T => Color.Color8(186, 85, 255),
        PieceType.S => Color.Color8(68, 232, 106),
        PieceType.Z => Color.Color8(255, 76, 96),
        PieceType.J => Color.Color8(68, 130, 255),
        PieceType.L => Color.Color8(255, 150, 50),
        _ => Color.Color8(160, 170, 185),
    };

    public static Color GetCellColor(CellKind kind) => kind switch
    {
        CellKind.I => GetPieceColor(PieceType.I),
        CellKind.O => GetPieceColor(PieceType.O),
        CellKind.T => GetPieceColor(PieceType.T),
        CellKind.S => GetPieceColor(PieceType.S),
        CellKind.Z => GetPieceColor(PieceType.Z),
        CellKind.J => GetPieceColor(PieceType.J),
        CellKind.L => GetPieceColor(PieceType.L),
        CellKind.Garbage => Color.Color8(92, 106, 126),
        _ => Colors.Transparent,
    };

    public static void DrawStyledCell(CanvasItem item, Rect2 rect, CellKind kind, bool hollow = false, float alpha = 1f)
    {
        if (!hollow && !ArcadeTheme.UseClassicBlockSkin)
        {
            var tex = ArcadeTheme.GetBlockTexture(kind);
            if (tex is not null)
            {
                // Slight soft outer drop/glow cushion for vibrant jelly readability
                var pad = Math.Max(0.5f, rect.Size.X * 0.02f);
                var drawRect = new Rect2(rect.Position + new Vector2(pad, pad), rect.Size - new Vector2(pad * 2f, pad * 2f));
                item.DrawTextureRect(tex, drawRect, false, new Color(1f, 1f, 1f, alpha));
                return;
            }
        }

        DrawStyledCell(item, rect, GetCellColor(kind), hollow, alpha);
    }

    public static void DrawStyledCell(CanvasItem item, Rect2 rect, Color color, bool hollow = false, float alpha = 1f)
    {
        var pad = Math.Max(1f, rect.Size.X * 0.06f);
        var inner = new Rect2(rect.Position + new Vector2(pad, pad), rect.Size - new Vector2(pad * 2f, pad * 2f));

        if (hollow)
        {
            var outline = color with { A = 0.80f * alpha };
            var fill = color with { A = 0.12f * alpha };
            var glow = color with { A = 0.24f * alpha };
            item.DrawRect(rect, glow, filled: false, width: Math.Max(1f, rect.Size.X * 0.05f));
            item.DrawRect(inner, fill, filled: true);
            item.DrawRect(inner, outline, filled: false, width: Math.Max(1.8f, rect.Size.X * 0.09f));
            return;
        }

        // Subtle outer glow
        item.DrawRect(rect, color with { A = 0.18f * alpha }, filled: true);
        // Main fill
        item.DrawRect(inner, color with { A = 0.92f * alpha }, filled: true);

        // Top/left highlight bevel
        var hi = color.Lightened(0.42f) with { A = 0.78f * alpha };
        var bevel = Math.Max(1.5f, inner.Size.X * 0.14f);
        item.DrawRect(new Rect2(inner.Position, new Vector2(inner.Size.X, bevel)), hi, filled: true);
        item.DrawRect(new Rect2(inner.Position, new Vector2(bevel, inner.Size.Y)), hi, filled: true);

        // Bottom/right shadow bevel
        var sh = color.Darkened(0.40f) with { A = 0.85f * alpha };
        item.DrawRect(new Rect2(new Vector2(inner.Position.X, inner.End.Y - bevel), new Vector2(inner.Size.X, bevel)), sh, filled: true);
        item.DrawRect(new Rect2(new Vector2(inner.End.X - bevel, inner.Position.Y), new Vector2(bevel, inner.Size.Y)), sh, filled: true);

        // Crisp neon inner core highlight
        var corePad = inner.Size.X * 0.28f;
        if (inner.Size.X > corePad * 2.2f)
        {
            item.DrawRect(
                new Rect2(inner.Position + new Vector2(corePad, corePad), inner.Size - new Vector2(corePad * 2f, corePad * 2f)),
                color.Lightened(0.25f) with { A = 0.35f * alpha },
                filled: true);
        }
    }

    public static void DrawDashedRect(CanvasItem item, Rect2 rect, Color color, float width = 2f, float dashLen = 4f, float gapLen = 3f)
    {
        DrawDashedLineSegment(item, rect.Position, new Vector2(rect.End.X, rect.Position.Y), color, width, dashLen, gapLen);
        DrawDashedLineSegment(item, new Vector2(rect.End.X, rect.Position.Y), rect.End, color, width, dashLen, gapLen);
        DrawDashedLineSegment(item, rect.End, new Vector2(rect.Position.X, rect.End.Y), color, width, dashLen, gapLen);
        DrawDashedLineSegment(item, new Vector2(rect.Position.X, rect.End.Y), rect.Position, color, width, dashLen, gapLen);
    }

    private static void DrawDashedLineSegment(CanvasItem item, Vector2 from, Vector2 to, Color color, float width, float dashLen, float gapLen)
    {
        var diff = to - from;
        var length = diff.Length();
        if (length <= 0.001f)
        {
            return;
        }

        var dir = diff / length;
        var dist = 0f;
        while (dist < length)
        {
            var end = Math.Min(dist + dashLen, length);
            item.DrawLine(from + dir * dist, from + dir * end, color, width, antialiased: false);
            dist += dashLen + gapLen;
        }
    }

    public static StyleBoxFlat MakeFlatPanelStyle(Color bg, Color border, int borderWidth = 1, int radius = 8)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
        };
    }

    public static StyleBoxFlat MakePanelStyle(Color bg, Color border, int borderWidth = 1, int radius = 8)
        => MakeFlatPanelStyle(bg, border, borderWidth, radius);

    public static Button MakeStyledButton(string text, Color accent, int fontSize = 18, Texture2D? icon = null)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        if (icon is not null)
        {
            btn.Icon = icon;
            btn.ExpandIcon = true;
            btn.IconAlignment = HorizontalAlignment.Left;
            btn.AddThemeConstantOverride("icon_max_width", 36);
            btn.AddThemeConstantOverride("h_separation", 12);
        }

        ArcadeTheme.ApplyArcadeTextStyle(btn, fontSize, Colors.White, outlineSize: fontSize >= 22 ? 4 : fontSize >= 20 ? 3 : 2);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_pressed_color", Color.Color8(255, 246, 200));
        btn.AddThemeColorOverride("font_disabled_color", TextMuted with { A = 0.7f });

        btn.AddThemeStyleboxOverride("normal", ArcadeTheme.MakeArcadeButtonStyle(accent, hover: false, pressed: false, disabled: false));
        btn.AddThemeStyleboxOverride("hover", ArcadeTheme.MakeArcadeButtonStyle(accent, hover: true, pressed: false, disabled: false));
        btn.AddThemeStyleboxOverride("pressed", ArcadeTheme.MakeArcadeButtonStyle(accent, hover: false, pressed: true, disabled: false));
        btn.AddThemeStyleboxOverride("disabled", ArcadeTheme.MakeArcadeButtonStyle(accent, hover: false, pressed: false, disabled: true));
        ArcadeTheme.AttachButtonJuice(btn);
        return btn;
    }
}
