using Godot;
using Tetris.Core.Model;
using Tetris.Godot.Persistence;

namespace Tetris.Godot.Render;

/// <summary>
/// Centralized loader and theme helper for Modern Japanese Arcade UI assets,
/// open-source fonts, background shaders, button juice tweens, and user skin/effect toggles.
/// 100% NativeAOT-safe (no reflection).
/// </summary>
public static class ArcadeTheme
{
    private const string UiRoot = "res://Assets/UI";
    private const string DisplayFontPath = "res://Assets/Fonts/ArcadeDisplay.ttf";
    private const string CjkFontPath = "res://Assets/Fonts/ArcadeCJK.ttf";
    private const string BgShaderPath = "res://Assets/Shaders/arcade_bg.gdshader";

    private static readonly Dictionary<string, Texture2D?> TextureCache = new();
    private static Font? _uiFont;
    private static bool _uiFontLoaded;
    private static Shader? _bgShader;
    private static bool _bgShaderLoaded;

    public static bool UseClassicBlockSkin { get; private set; }
    public static bool SimpleEffectsMode { get; private set; }

    public static void ApplySettings(SettingsData settings)
    {
        UseClassicBlockSkin = settings.UseClassicBlockSkin;
        SimpleEffectsMode = settings.SimpleEffectsMode;
    }

    public static Font GetUiFont()
    {
        if (_uiFontLoaded)
        {
            return _uiFont ?? ThemeDB.FallbackFont;
        }

        _uiFontLoaded = true;
        var display = ResourceLoader.Exists(DisplayFontPath) ? ResourceLoader.Load<FontFile>(DisplayFontPath) : null;
        var cjk = ResourceLoader.Exists(CjkFontPath) ? ResourceLoader.Load<FontFile>(CjkFontPath) : null;

        if (display is not null)
        {
            var variation = new FontVariation
            {
                BaseFont = display,
                VariationEmbolden = 0.22f,
            };
            if (cjk is not null)
            {
                variation.Fallbacks = [cjk];
            }

            _uiFont = variation;
            return _uiFont;
        }

        if (cjk is not null)
        {
            _uiFont = cjk;
            return _uiFont;
        }

        _uiFont = ThemeDB.FallbackFont;
        return _uiFont;
    }

    public static Texture2D? LoadTextureCached(string path)
    {
        if (TextureCache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        var tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        TextureCache[path] = tex;
        return tex;
    }

    public static Texture2D? GetLogoTexture() => LoadTextureCached($"{UiRoot}/logo_tetris.png");

    public static Texture2D? GetBackgroundTexture(bool isGameplay)
        => LoadTextureCached(isGameplay
            ? $"{UiRoot}/Backgrounds/gameplay_bg.jpg"
            : $"{UiRoot}/Backgrounds/menu_bg.jpg");

    public static Texture2D? GetBlockTexture(CellKind kind) => kind switch
    {
        CellKind.I => LoadTextureCached($"{UiRoot}/Blocks/block_i.png"),
        CellKind.O => LoadTextureCached($"{UiRoot}/Blocks/block_o.png"),
        CellKind.T => LoadTextureCached($"{UiRoot}/Blocks/block_t.png"),
        CellKind.S => LoadTextureCached($"{UiRoot}/Blocks/block_s.png"),
        CellKind.Z => LoadTextureCached($"{UiRoot}/Blocks/block_z.png"),
        CellKind.J => LoadTextureCached($"{UiRoot}/Blocks/block_j.png"),
        CellKind.L => LoadTextureCached($"{UiRoot}/Blocks/block_l.png"),
        CellKind.Garbage => LoadTextureCached($"{UiRoot}/Blocks/block_garbage.png"),
        _ => null,
    };

    public static Texture2D? GetBlockTexture(PieceType type) => type switch
    {
        PieceType.I => GetBlockTexture(CellKind.I),
        PieceType.O => GetBlockTexture(CellKind.O),
        PieceType.T => GetBlockTexture(CellKind.T),
        PieceType.S => GetBlockTexture(CellKind.S),
        PieceType.Z => GetBlockTexture(CellKind.Z),
        PieceType.J => GetBlockTexture(CellKind.J),
        PieceType.L => GetBlockTexture(CellKind.L),
        _ => null,
    };

    public static Texture2D? GetModeIcon(string key) => key switch
    {
        "marathon" => LoadTextureCached($"{UiRoot}/Icons/mode_marathon.png"),
        "sprint" => LoadTextureCached($"{UiRoot}/Icons/mode_sprint.png"),
        "tspin" => LoadTextureCached($"{UiRoot}/Icons/mode_tspin.png"),
        "versus" => LoadTextureCached($"{UiRoot}/Icons/mode_versus.png"),
        _ => null,
    };

    public static Texture2D? GetResultBadge(string key) => key switch
    {
        "victory" => LoadTextureCached($"{UiRoot}/Badges/badge_victory.png"),
        "clear" => LoadTextureCached($"{UiRoot}/Badges/badge_clear.png"),
        "ko" => LoadTextureCached($"{UiRoot}/Badges/badge_ko.png"),
        _ => null,
    };

    public static Texture2D? GetPadCapTexture(string colorKey) => colorKey switch
    {
        "cyan" => LoadTextureCached($"{UiRoot}/Kit/pad_cyan.png"),
        "purple" => LoadTextureCached($"{UiRoot}/Kit/pad_purple.png"),
        "orange" => LoadTextureCached($"{UiRoot}/Kit/pad_orange.png"),
        "pink" => LoadTextureCached($"{UiRoot}/Kit/pad_pink.png"),
        _ => null,
    };

    public static TextureRect CreateArcadeBackground(bool isGameplay)
    {
        var tex = GetBackgroundTexture(isGameplay);
        var rect = new TextureRect
        {
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        if (!_bgShaderLoaded)
        {
            _bgShaderLoaded = true;
            _bgShader = ResourceLoader.Exists(BgShaderPath) ? ResourceLoader.Load<Shader>(BgShaderPath) : null;
        }

        if (_bgShader is not null)
        {
            var mat = new ShaderMaterial { Shader = _bgShader };
            mat.SetShaderParameter("u_anim_enabled", SimpleEffectsMode ? 0f : 1f);
            mat.SetShaderParameter("u_danger_level", 0f);
            mat.SetShaderParameter("u_sweep_strength", isGameplay ? 0.08f : 0.16f);
            mat.SetShaderParameter("u_sparkle_strength", isGameplay ? 0.10f : 0.18f);
            mat.SetShaderParameter("u_vignette_strength", isGameplay ? 0.24f : 0.12f);
            rect.Material = mat;
        }

        return rect;
    }

    public static void UpdateBackgroundShader(TextureRect? bgRect, float dangerLevel)
    {
        if (bgRect?.Material is ShaderMaterial mat)
        {
            mat.SetShaderParameter("u_anim_enabled", SimpleEffectsMode ? 0f : 1f);
            mat.SetShaderParameter("u_danger_level", Math.Clamp(dangerLevel, 0f, 1f));
        }
    }

    public static void ApplyArcadeTextStyle(Control control, int fontSize, Color? fontColor = null, int outlineSize = 4, Color? outlineColor = null)
    {
        control.AddThemeFontOverride("font", GetUiFont());
        control.AddThemeFontSizeOverride("font_size", fontSize);
        if (fontColor.HasValue)
        {
            control.AddThemeColorOverride("font_color", fontColor.Value);
        }

        control.AddThemeColorOverride("font_outline_color", outlineColor ?? Color.Color8(14, 18, 48, 235));
        control.AddThemeConstantOverride("outline_size", outlineSize);
    }

    public static StyleBox MakeGlassPanelStyle(bool square = false, int contentPadX = 14, int contentPadY = 12, Color? modulate = null)
    {
        var tex = LoadTextureCached(square ? $"{UiRoot}/Kit/panel_square.png" : $"{UiRoot}/Kit/panel_card.png");
        if (tex is null)
        {
            return ThemePalette.MakeFlatPanelStyle(Color.Color8(18, 24, 54, 218), ThemePalette.BorderAccent, 2, 12);
        }

        var margin = square ? 34f : 36f;
        return new StyleBoxTexture
        {
            Texture = tex,
            TextureMarginLeft = margin,
            TextureMarginRight = margin,
            TextureMarginTop = margin,
            TextureMarginBottom = margin,
            ContentMarginLeft = contentPadX,
            ContentMarginRight = contentPadX,
            ContentMarginTop = contentPadY,
            ContentMarginBottom = contentPadY,
            ModulateColor = modulate ?? Colors.White,
        };
    }

    public static StyleBox MakeArcadeButtonStyle(Color accent, bool hover, bool pressed, bool disabled)
    {
        var (texPath, tint) = PickButtonTexture(accent);
        var tex = LoadTextureCached(texPath);
        if (tex is null)
        {
            var bg = disabled
                ? ThemePalette.PanelBgDark
                : pressed
                    ? accent with { A = 0.42f }
                    : hover
                        ? ThemePalette.PanelBg.Lightened(0.10f)
                        : ThemePalette.PanelBg;
            return ThemePalette.MakeFlatPanelStyle(bg, disabled ? ThemePalette.Border : accent, 2, 10);
        }

        var modulate = tint;
        if (disabled)
        {
            modulate = new Color(0.45f, 0.48f, 0.58f, 0.72f);
        }
        else if (pressed)
        {
            modulate = tint.Darkened(0.18f);
        }
        else if (hover)
        {
            modulate = new Color(
                Math.Min(1.22f, tint.R * 1.16f),
                Math.Min(1.22f, tint.G * 1.16f),
                Math.Min(1.22f, tint.B * 1.16f),
                1f);
        }

        return new StyleBoxTexture
        {
            Texture = tex,
            TextureMarginLeft = 40f,
            TextureMarginRight = 40f,
            TextureMarginTop = 32f,
            TextureMarginBottom = 38f,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = pressed ? 10f : 6f,
            ContentMarginBottom = pressed ? 8f : 12f,
            ModulateColor = modulate,
        };
    }

    private static (string Path, Color Tint) PickButtonTexture(Color accent)
    {
        // Choose the closest crisp base texture among Cyan, Purple, and Gold to minimize tint distortion.
        var lum = 0.299f * accent.R + 0.587f * accent.G + 0.114f * accent.B;
        var sat = Math.Max(accent.R, Math.Max(accent.G, accent.B)) - Math.Min(accent.R, Math.Min(accent.G, accent.B));

        // Muted/neutral gray buttons (e.g. Back/Quit) -> cooled slate cyan
        if (sat < 0.16f && lum < 0.78f)
        {
            return ($"{UiRoot}/Kit/btn_cyan.png", new Color(0.62f, 0.68f, 0.85f, 0.96f));
        }

        // Purple / magenta / pink hues
        if (accent.B > 0.55f && accent.R > 0.45f && accent.G < 0.60f)
        {
            return ($"{UiRoot}/Kit/btn_purple.png", Colors.White);
        }

        // Red / coral danger buttons -> crimson-tinted purple/gold blend
        if (accent.R > 0.75f && accent.G < 0.45f && accent.B < 0.55f)
        {
            return ($"{UiRoot}/Kit/btn_purple.png", new Color(1.0f, 0.48f, 0.56f, 1f));
        }

        // Gold / yellow / orange warm hues
        if (accent.R > 0.75f && accent.G > 0.48f && accent.B < 0.55f)
        {
            return ($"{UiRoot}/Kit/btn_gold.png", Colors.White);
        }

        // Default electric cyan / blue / emerald
        if (accent.G > 0.72f && accent.B < 0.55f)
        {
            return ($"{UiRoot}/Kit/btn_cyan.png", new Color(0.55f, 1.0f, 0.70f, 1f));
        }

        return ($"{UiRoot}/Kit/btn_cyan.png", Colors.White);
    }

    public static void AttachButtonJuice(Button btn)
    {
        btn.Resized += () => btn.PivotOffset = btn.Size * 0.5f;
        btn.MouseEntered += () =>
        {
            if (SimpleEffectsMode || btn.Disabled)
            {
                return;
            }

            btn.PivotOffset = btn.Size * 0.5f;
            var tw = btn.CreateTween();
            tw.TweenProperty(btn, "scale", new Vector2(1.035f, 1.035f), 0.10f)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);
        };
        btn.MouseExited += () =>
        {
            btn.PivotOffset = btn.Size * 0.5f;
            var tw = btn.CreateTween();
            tw.TweenProperty(btn, "scale", Vector2.One, 0.10f)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);
        };
        btn.ButtonDown += () =>
        {
            if (SimpleEffectsMode || btn.Disabled)
            {
                return;
            }

            btn.PivotOffset = btn.Size * 0.5f;
            var tw = btn.CreateTween();
            tw.TweenProperty(btn, "scale", new Vector2(0.955f, 0.955f), 0.06f)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);
        };
        btn.ButtonUp += () =>
        {
            btn.PivotOffset = btn.Size * 0.5f;
            var tw = btn.CreateTween();
            tw.TweenProperty(btn, "scale", btn.IsHovered() && !SimpleEffectsMode ? new Vector2(1.03f, 1.03f) : Vector2.One, 0.12f)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);
        };
    }

    public static void AnimateModalPopIn(Control panel)
    {
        if (SimpleEffectsMode)
        {
            panel.Scale = Vector2.One;
            panel.Modulate = Colors.White;
            return;
        }

        panel.PivotOffset = panel.Size * 0.5f;
        panel.Scale = new Vector2(0.86f, 0.86f);
        panel.Modulate = new Color(1f, 1f, 1f, 0f);
        var tw = panel.CreateTween().SetParallel(true);
        tw.TweenProperty(panel, "scale", Vector2.One, 0.24f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        tw.TweenProperty(panel, "modulate:a", 1f, 0.16f)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
    }
}
