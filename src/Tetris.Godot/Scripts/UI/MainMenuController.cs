using Godot;
using Tetris.Core.Model;
using Tetris.Core.Practice;
using Tetris.Godot.Audio;
using Tetris.Godot.GameInput;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

public sealed partial class MainMenuController : Control
{
    private SettingsData _settings = null!;
    private RecordsData _records = null!;
    private AudioController _audio = null!;
    private SettingsPanel _settingsPanel = null!;
    private TextureRect _bgRect = null!;
    private TextureRect? _logoRect;
    private float _logoFloatTime;
    private float _logoBaseY;
    private bool _logoBaseCaptured;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _settings = SettingsStore.Load();
        _records = RecordsStore.Load();
        ArcadeTheme.ApplySettings(_settings);
        GravityOrientationController.EnsureAttached(GetTree(), _settings);

        _audio = new AudioController { Name = "AudioController" };
        AddChild(_audio);
        _audio.ApplySettings(_settings);

        BuildUi();

        _settingsPanel = new SettingsPanel { Name = "SettingsPanel" };
        _settingsPanel.SettingsChanged += s =>
        {
            _settings = s;
            ArcadeTheme.ApplySettings(s);
            ArcadeTheme.UpdateBackgroundShader(_bgRect, 0f);
            _audio.ApplySettings(s);
        };
        AddChild(_settingsPanel);
    }

    public override void _Process(double delta)
    {
        if (_logoRect is null || ArcadeTheme.SimpleEffectsMode)
        {
            return;
        }

        if (!_logoBaseCaptured && _logoRect.Size.Y > 0f)
        {
            _logoBaseY = _logoRect.Position.Y;
            _logoBaseCaptured = true;
        }

        if (_logoBaseCaptured)
        {
            _logoFloatTime += (float)delta;
            _logoRect.Position = new Vector2(_logoRect.Position.X, _logoBaseY + MathF.Sin(_logoFloatTime * 2.1f) * 4.5f);
        }
    }

    private void BuildUi()
    {
        _bgRect = ArcadeTheme.CreateArcadeBackground(isGameplay: false);
        AddChild(_bgRect);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 52);
        center.AddChild(hbox);

        // Left: Logo & Mode Buttons
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(400f, 0f) };
        left.AddThemeConstantOverride("separation", 12);
        hbox.AddChild(left);

        var logoTex = ArcadeTheme.GetLogoTexture();
        if (logoTex is not null)
        {
            _logoRect = new TextureRect
            {
                Texture = logoTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(0f, 118f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            left.AddChild(_logoRect);
        }
        else
        {
            var title = new Label
            {
                Text = "TETRIS",
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            ArcadeTheme.ApplyArcadeTextStyle(title, 68, ThemePalette.GetPieceColor(PieceType.I), outlineSize: 6);
            left.AddChild(title);
        }

        var subtitle = new Label
        {
            Text = "MODERN LAN VERSUS  ·  ARCADE EDITION",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(subtitle, 16, ThemePalette.AccentGold, outlineSize: 3);
        left.AddChild(subtitle);

        left.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 6f) });

        var marathonBtn = ThemePalette.MakeStyledButton("无尽马拉松", ThemePalette.GetPieceColor(PieceType.I), 25, ArcadeTheme.GetModeIcon("marathon"));
        marathonBtn.CustomMinimumSize = new Vector2(0f, 62f);
        marathonBtn.Pressed += () => LaunchSinglePlayer(GameMode.Marathon);
        left.AddChild(marathonBtn);

        var sprintBtn = ThemePalette.MakeStyledButton("40 行竞速", ThemePalette.AccentGold, 25, ArcadeTheme.GetModeIcon("sprint"));
        sprintBtn.CustomMinimumSize = new Vector2(0f, 62f);
        sprintBtn.Pressed += () => LaunchSinglePlayer(GameMode.Sprint40L);
        left.AddChild(sprintBtn);

        var practiceBtn = ThemePalette.MakeStyledButton(
            $"T-Spin 练习 ({_records.TSpinPracticeClearedCount}/{TSpinLevelCatalog.TotalLevels})",
            ThemePalette.GetPieceColor(PieceType.T).Lightened(0.18f),
            23,
            ArcadeTheme.GetModeIcon("tspin"));
        practiceBtn.CustomMinimumSize = new Vector2(0f, 62f);
        practiceBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            GetTree().ChangeSceneToFile("res://Scenes/TSpinPractice.tscn");
        };
        left.AddChild(practiceBtn);

        var lanBtn = ThemePalette.MakeStyledButton("局域网 1v1 对战", ThemePalette.GetPieceColor(PieceType.Z), 24, ArcadeTheme.GetModeIcon("versus"));
        lanBtn.CustomMinimumSize = new Vector2(0f, 62f);
        lanBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
        };
        left.AddChild(lanBtn);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 12);
        left.AddChild(bottomRow);

        var settingsBtn = ThemePalette.MakeStyledButton("设置 / 皮肤 / 音效", ThemePalette.BorderAccent, 20);
        settingsBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        settingsBtn.CustomMinimumSize = new Vector2(0f, 54f);
        settingsBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            _settingsPanel.Open(_settings);
        };
        bottomRow.AddChild(settingsBtn);

        var quitBtn = ThemePalette.MakeStyledButton("退出", ThemePalette.TextMuted, 20);
        quitBtn.CustomMinimumSize = new Vector2(116f, 54f);
        quitBtn.Pressed += () => GetTree().Quit(0);
        bottomRow.AddChild(quitBtn);

        // Right: Glass Records & Controls Summary
        var rightPanel = new PanelContainer { CustomMinimumSize = new Vector2(440f, 0f) };
        rightPanel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 16, contentPadY: 16));
        hbox.AddChild(rightPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 22);
        margin.AddThemeConstantOverride("margin_right", 22);
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        rightPanel.AddChild(margin);

        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 12);
        margin.AddChild(rv);

        var recHeader = new Label { Text = "个人最佳记录" };
        ArcadeTheme.ApplyArcadeTextStyle(recHeader, 26, ThemePalette.AccentGold, outlineSize: 4);
        rv.AddChild(recHeader);

        AddStatLine(rv, "马拉松最高分", _records.MarathonBestScore.ToString("N0"));
        AddStatLine(rv, "最高行数 / 等级", $"{_records.MarathonBestLines} / Lv.{_records.MarathonBestLevel}");
        AddStatLine(rv, "累计 T-Spin", _records.MarathonTotalTSpins.ToString());
        AddStatLine(rv, "马拉松最佳 PPS", _records.MarathonBestPps > 0 ? $"{_records.MarathonBestPps:F2}" : "--");

        var sep = new HSeparator();
        rv.AddChild(sep);

        var sprintTimeStr = _records.SprintBestTimeMs > 0
            ? FormatTimeMs(_records.SprintBestTimeMs)
            : "--:--.--";
        AddStatLine(rv, "40L 最佳用时", sprintTimeStr);
        AddStatLine(rv, "40L 最佳 PPS", _records.SprintBestPps > 0 ? $"{_records.SprintBestPps:F2}" : "--");

        BuildVersionLabel();

        // Android 端为触控/手柄操作，隐藏 PC 键盘键位说明
        if (OS.HasFeature("android"))
        {
            return;
        }

        var sep2 = new HSeparator();
        rv.AddChild(sep2);

        var ctrlHeader = new Label { Text = "键盘默认键位" };
        ArcadeTheme.ApplyArcadeTextStyle(ctrlHeader, 21, ThemePalette.CounterCyan, outlineSize: 3);
        rv.AddChild(ctrlHeader);

        var ctrlBody = new Label
        {
            Text = "← / →  左右移动   ·   ↓  加速下落\n" +
                   "↑ / Space  直落定位 (Hard Drop)\n" +
                   "Z  逆时针   ·   X  顺时针   ·   A  180°\n" +
                   "C / Shift  暂存 (Hold)   ·   Esc  暂停\n" +
                   "R  重开   ·   F9  调试注入 4 行垃圾行",
        };
        ArcadeTheme.ApplyArcadeTextStyle(ctrlBody, 16, ThemePalette.TextMuted, outlineSize: 2);
        rv.AddChild(ctrlBody);
    }

    private void BuildVersionLabel()
    {
        var versionLabel = new Label
        {
            Name = "VersionLabel",
            Text = FormatVersion(ProjectSettings.GetSetting("application/config/version").AsString()),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        ArcadeTheme.ApplyArcadeTextStyle(versionLabel, 16, ThemePalette.TextMuted, outlineSize: 2);
        versionLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.KeepSize, 16);
        versionLabel.GrowHorizontal = GrowDirection.Begin;
        versionLabel.GrowVertical = GrowDirection.Begin;
        AddChild(versionLabel);
    }

    internal static string FormatVersion(string? version)
    {
        var trimmed = (version ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return "dev";
        }

        return trimmed.StartsWith('v') ? trimmed : $"v{trimmed}";
    }

    private void LaunchSinglePlayer(GameMode mode)
    {
        _audio.PlaySfx(SfxKind.UiClick);
        GameSessionArgs.PendingMode = mode;
        GetTree().ChangeSceneToFile("res://Scenes/SinglePlayer.tscn");
    }

    private static void AddStatLine(VBoxContainer parent, string label, string value)
    {
        var row = new HBoxContainer();
        var k = new Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ArcadeTheme.ApplyArcadeTextStyle(k, 18, ThemePalette.TextMuted, outlineSize: 2);
        row.AddChild(k);

        var v = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right };
        ArcadeTheme.ApplyArcadeTextStyle(v, 20, Colors.White, outlineSize: 3);
        row.AddChild(v);
        parent.AddChild(row);
    }

    internal static string FormatTimeMs(int ms)
    {
        var totalSeconds = ms / 1000;
        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;
        var centis = (ms % 1000) / 10;
        return $"{minutes:00}:{seconds:00}.{centis:00}";
    }
}
