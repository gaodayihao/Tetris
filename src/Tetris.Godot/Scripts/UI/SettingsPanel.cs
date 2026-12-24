using Godot;
using Tetris.Godot.GameInput;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

public sealed partial class SettingsPanel : Control
{
    private SettingsData _settings = new();
    private HSlider _bgmSlider = null!;
    private HSlider _sfxSlider = null!;
    private CheckButton _bgmMute = null!;
    private CheckButton _sfxMute = null!;
    private HSlider _dasSlider = null!;
    private HSlider _arrSlider = null!;
    private OptionButton _sdfOption = null!;
    private CheckButton _forcePad = null!;
    private CheckButton _classicSkin = null!;
    private CheckButton _simpleEffects = null!;
    private CheckButton _autoRotateLandscape = null!;
    private PanelContainer _panel = null!;
    private LayoutCustomizeOverlay _layoutOverlay = null!;
    private Label _bgmVal = null!;
    private Label _sfxVal = null!;
    private Label _dasVal = null!;
    private Label _arrVal = null!;

    public event Action<SettingsData>? SettingsChanged;
    public event Action? Closed;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;

        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.72f),
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        _panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(740f, 620f),
        };
        _panel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 12, contentPadY: 12));
        center.AddChild(_panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        _panel.AddChild(margin);

        var outerVBox = new VBoxContainer();
        outerVBox.AddThemeConstantOverride("separation", 12);
        margin.AddChild(outerVBox);

        var title = new Label
        {
            Text = "设置",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(title, 30, Colors.White, outlineSize: 4);
        outerVBox.AddChild(title);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        outerVBox.AddChild(scroll);

        var vbox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(vbox);

        (_bgmSlider, _bgmVal) = AddSliderRow(vbox, "BGM 音量", 0, 100, 1, v =>
        {
            _settings.BgmVolume = (float)(v / 100.0);
            _bgmVal.Text = $"{(int)v}%";
            EmitChanged();
        });
        _bgmMute = AddToggleRow(vbox, "BGM 静音", on =>
        {
            _settings.BgmMuted = on;
            EmitChanged();
        });

        (_sfxSlider, _sfxVal) = AddSliderRow(vbox, "音效音量", 0, 100, 1, v =>
        {
            _settings.SfxVolume = (float)(v / 100.0);
            _sfxVal.Text = $"{(int)v}%";
            EmitChanged();
        });
        _sfxMute = AddToggleRow(vbox, "音效静音", on =>
        {
            _settings.SfxMuted = on;
            EmitChanged();
        });

        (_dasSlider, _dasVal) = AddSliderRow(vbox, "DAS 延迟", 50, 300, 5, v =>
        {
            _settings.DasMs = (int)v;
            _dasVal.Text = $"{(int)v} ms";
            EmitChanged();
        });
        (_arrSlider, _arrVal) = AddSliderRow(vbox, "ARR 重复", 0, 100, 1, v =>
        {
            _settings.ArrMs = (int)v;
            _arrVal.Text = v <= 0 ? "0 ms (瞬移)" : $"{(int)v} ms";
            EmitChanged();
        });

        var sdfRow = new HBoxContainer();
        sdfRow.AddThemeConstantOverride("separation", 12);
        var sdfLbl = new Label { Text = "软降倍率 (SDF)", CustomMinimumSize = new Vector2(180f, 0f) };
        sdfLbl.AddThemeFontSizeOverride("font_size", 18);
        sdfLbl.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        sdfRow.AddChild(sdfLbl);
        _sdfOption = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _sdfOption.AddThemeFontSizeOverride("font_size", 18);
        _sdfOption.CustomMinimumSize = new Vector2(0f, 42f);
        _sdfOption.AddItem("5×", 5);
        _sdfOption.AddItem("10×", 10);
        _sdfOption.AddItem("20× (默认)", 20);
        _sdfOption.AddItem("∞ 瞬降", 0);
        _sdfOption.ItemSelected += idx =>
        {
            _settings.SoftDropFactor = _sdfOption.GetItemId((int)idx);
            EmitChanged();
        };
        sdfRow.AddChild(_sdfOption);
        vbox.AddChild(sdfRow);

        _forcePad = AddToggleRow(vbox, "强制显示虚拟按键 (PC调试)", on =>
        {
            _settings.ForceShowVirtualPad = on;
            EmitChanged();
        });

        _classicSkin = AddToggleRow(vbox, "经典极简方块皮肤 (关闭高光果冻块)", on =>
        {
            _settings.UseClassicBlockSkin = on;
            ArcadeTheme.ApplySettings(_settings);
            EmitChanged();
        });

        _simpleEffects = AddToggleRow(vbox, "简洁特效 / 省电模式 (关闭动态背景与粒子)", on =>
        {
            _settings.SimpleEffectsMode = on;
            ArcadeTheme.ApplySettings(_settings);
            EmitChanged();
        });

        _autoRotateLandscape = AddToggleRow(vbox, "重力自动翻转横屏 (锁定竖屏时生效)", on =>
        {
            _settings.AutoRotateLandscape = on;
            GravityOrientationController.ApplySettings(_settings);
            EmitChanged();
        });

        var layoutBtnRow = new HBoxContainer();
        layoutBtnRow.AddThemeConstantOverride("separation", 14);
        vbox.AddChild(layoutBtnRow);

        var customizeBtn = ThemePalette.MakeStyledButton("自定义按键大小与布局", ThemePalette.CounterCyan, 19);
        customizeBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        customizeBtn.CustomMinimumSize = new Vector2(0f, 50f);
        customizeBtn.Pressed += () => _layoutOverlay.Open(_settings);
        layoutBtnRow.AddChild(customizeBtn);

        var resetLayoutBtn = ThemePalette.MakeStyledButton("一键重置布局", ThemePalette.WarnOrange, 18);
        resetLayoutBtn.CustomMinimumSize = new Vector2(170f, 50f);
        resetLayoutBtn.Pressed += () =>
        {
            _settings.ResetLayoutDefaults();
            EmitChanged();
        };
        layoutBtnRow.AddChild(resetLayoutBtn);

        var closeBtn = ThemePalette.MakeStyledButton("完成", ThemePalette.BorderAccent, 20);
        closeBtn.CustomMinimumSize = new Vector2(220f, 50f);
        closeBtn.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        closeBtn.Pressed += () =>
        {
            Visible = false;
            Closed?.Invoke();
        };
        outerVBox.AddChild(closeBtn);

        _layoutOverlay = new LayoutCustomizeOverlay { Name = "LayoutCustomizeOverlay" };
        _layoutOverlay.SettingsChanged += s =>
        {
            _settings = s;
            SettingsChanged?.Invoke(s);
        };
        AddChild(_layoutOverlay);
    }

    public void Open(SettingsData settings)
    {
        _settings = settings;
        _bgmSlider.SetValueNoSignal(Math.Round(settings.BgmVolume * 100f));
        _bgmVal.Text = $"{(int)Math.Round(settings.BgmVolume * 100f)}%";
        _bgmMute.SetPressedNoSignal(settings.BgmMuted);

        _sfxSlider.SetValueNoSignal(Math.Round(settings.SfxVolume * 100f));
        _sfxVal.Text = $"{(int)Math.Round(settings.SfxVolume * 100f)}%";
        _sfxMute.SetPressedNoSignal(settings.SfxMuted);

        _dasSlider.SetValueNoSignal(settings.DasMs);
        _dasVal.Text = $"{settings.DasMs} ms";

        _arrSlider.SetValueNoSignal(settings.ArrMs);
        _arrVal.Text = settings.ArrMs <= 0 ? "0 ms (瞬移)" : $"{settings.ArrMs} ms";

        var sdfIndex = settings.SoftDropFactor switch
        {
            5 => 0,
            10 => 1,
            20 => 2,
            0 => 3,
            _ => 2,
        };
        _sdfOption.Select(sdfIndex);
        _forcePad.SetPressedNoSignal(settings.ForceShowVirtualPad);
        _classicSkin.SetPressedNoSignal(settings.UseClassicBlockSkin);
        _simpleEffects.SetPressedNoSignal(settings.SimpleEffectsMode);
        _autoRotateLandscape.SetPressedNoSignal(settings.AutoRotateLandscape);
        Visible = true;
        ArcadeTheme.AnimateModalPopIn(_panel);
    }

    private void EmitChanged()
    {
        ArcadeTheme.ApplySettings(_settings);
        GravityOrientationController.ApplySettings(_settings);
        SettingsStore.Save(_settings);
        SettingsChanged?.Invoke(_settings);
    }

    private static (HSlider Slider, Label ValueLabel) AddSliderRow(
        VBoxContainer parent,
        string labelText,
        double min,
        double max,
        double step,
        Action<double> onChanged)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);

        var lbl = new Label { Text = labelText, CustomMinimumSize = new Vector2(180f, 0f) };
        ArcadeTheme.ApplyArcadeTextStyle(lbl, 19, ThemePalette.TextPrimary, outlineSize: 3);
        row.AddChild(lbl);

        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(0f, 34f),
        };
        slider.ValueChanged += v => onChanged(v);
        row.AddChild(slider);

        var valLbl = new Label
        {
            CustomMinimumSize = new Vector2(116f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        ArcadeTheme.ApplyArcadeTextStyle(valLbl, 19, ThemePalette.CounterCyan, outlineSize: 3);
        row.AddChild(valLbl);

        parent.AddChild(row);
        return (slider, valLbl);
    }

    private static CheckButton AddToggleRow(VBoxContainer parent, string text, Action<bool> onToggled)
    {
        var toggle = new CheckButton
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
        };
        ArcadeTheme.ApplyArcadeTextStyle(toggle, 19, ThemePalette.TextPrimary, outlineSize: 3);
        toggle.Toggled += on => onToggled(on);
        parent.AddChild(toggle);
        return toggle;
    }
}
