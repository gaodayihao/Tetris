using Godot;
using Tetris.Core.Model;
using Tetris.Core.Practice;
using Tetris.Godot.Audio;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

public sealed partial class MainMenuController : Control
{
    private SettingsData _settings = null!;
    private RecordsData _records = null!;
    private AudioController _audio = null!;
    private SettingsPanel _settingsPanel = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _settings = SettingsStore.Load();
        _records = RecordsStore.Load();

        _audio = new AudioController { Name = "AudioController" };
        AddChild(_audio);
        _audio.ApplySettings(_settings);

        BuildUi();

        _settingsPanel = new SettingsPanel { Name = "SettingsPanel" };
        _settingsPanel.SettingsChanged += s =>
        {
            _settings = s;
            _audio.ApplySettings(s);
        };
        AddChild(_settingsPanel);
    }

    private void BuildUi()
    {
        var bg = new ColorRect { Color = ThemePalette.Background };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 56);
        center.AddChild(hbox);

        // Left: Title & Buttons
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(360f, 0f) };
        left.AddThemeConstantOverride("separation", 16);
        hbox.AddChild(left);

        var title = new Label
        {
            Text = "TETRIS",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 68);
        title.AddThemeColorOverride("font_color", ThemePalette.GetPieceColor(PieceType.I));
        left.AddChild(title);

        var subtitle = new Label
        {
            Text = "MODERN LAN VERSUS  ·  FC 8-BIT EDITION",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        subtitle.AddThemeFontSizeOverride("font_size", 17);
        subtitle.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        left.AddChild(subtitle);

        left.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 18f) });

        var marathonBtn = ThemePalette.MakeStyledButton("无尽马拉松", ThemePalette.GetPieceColor(PieceType.I), 26);
        marathonBtn.CustomMinimumSize = new Vector2(0f, 62f);
        marathonBtn.Pressed += () => LaunchSinglePlayer(GameMode.Marathon);
        left.AddChild(marathonBtn);

        var sprintBtn = ThemePalette.MakeStyledButton("40 行竞速", ThemePalette.GetPieceColor(PieceType.T), 26);
        sprintBtn.CustomMinimumSize = new Vector2(0f, 62f);
        sprintBtn.Pressed += () => LaunchSinglePlayer(GameMode.Sprint40L);
        left.AddChild(sprintBtn);

        var practiceBtn = ThemePalette.MakeStyledButton(
            $"T-Spin 练习 ({_records.TSpinPracticeClearedCount}/{TSpinLevelCatalog.TotalLevels})",
            ThemePalette.GetPieceColor(PieceType.T).Lightened(0.18f),
            24);
        practiceBtn.CustomMinimumSize = new Vector2(0f, 60f);
        practiceBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            GetTree().ChangeSceneToFile("res://Scenes/TSpinPractice.tscn");
        };
        left.AddChild(practiceBtn);

        var lanBtn = ThemePalette.MakeStyledButton("局域网 1v1 对战", ThemePalette.GetPieceColor(PieceType.L), 25);
        lanBtn.CustomMinimumSize = new Vector2(0f, 60f);
        lanBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
        };
        left.AddChild(lanBtn);

        var settingsBtn = ThemePalette.MakeStyledButton("设置 (音效 / 手感 / 布局)", ThemePalette.BorderAccent, 22);
        settingsBtn.CustomMinimumSize = new Vector2(0f, 56f);
        settingsBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            _settingsPanel.Open(_settings);
        };
        left.AddChild(settingsBtn);

        var quitBtn = ThemePalette.MakeStyledButton("退出", ThemePalette.TextMuted, 20);
        quitBtn.CustomMinimumSize = new Vector2(0f, 50f);
        quitBtn.Pressed += () => GetTree().Quit(0);
        left.AddChild(quitBtn);

        // Right: Records & Controls Summary
        var rightPanel = new PanelContainer { CustomMinimumSize = new Vector2(420f, 0f) };
        rightPanel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, ThemePalette.Border, 1, 12));
        hbox.AddChild(rightPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 22);
        margin.AddThemeConstantOverride("margin_bottom", 22);
        rightPanel.AddChild(margin);

        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 12);
        margin.AddChild(rv);

        var recHeader = new Label { Text = "个人最佳记录" };
        recHeader.AddThemeFontSizeOverride("font_size", 24);
        recHeader.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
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

        var sep2 = new HSeparator();
        rv.AddChild(sep2);

        var ctrlHeader = new Label { Text = "键盘默认键位" };
        ctrlHeader.AddThemeFontSizeOverride("font_size", 20);
        ctrlHeader.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        rv.AddChild(ctrlHeader);

        var ctrlBody = new Label
        {
            Text = "← / →  左右移动   ·   ↓  加速下落\n" +
                   "↑ / Space  直落定位 (Hard Drop)\n" +
                   "Z  逆时针   ·   X  顺时针   ·   A  180°\n" +
                   "C / Shift  暂存 (Hold)   ·   Esc  暂停\n" +
                   "R  重开   ·   F9  调试注入 4 行垃圾行",
        };
        ctrlBody.AddThemeFontSizeOverride("font_size", 16);
        ctrlBody.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        rv.AddChild(ctrlBody);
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
        k.AddThemeFontSizeOverride("font_size", 18);
        k.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        row.AddChild(k);

        var v = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right };
        v.AddThemeFontSizeOverride("font_size", 19);
        v.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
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
