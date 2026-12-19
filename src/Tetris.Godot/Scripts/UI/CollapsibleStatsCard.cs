using Godot;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

/// <summary>
/// Compact score card that defaults to collapsed (score + optional primary sub-row like 40L lines),
/// and expands downward into a 2-column detail grid on tap/click without crowding the playfield.
/// Shared by single-player and 1v1 versus layouts.
/// </summary>
public sealed partial class CollapsibleStatsCard : PanelContainer
{
    private readonly Button _headerBtn;
    private readonly Label _chevronLabel;
    private readonly Label _scoreLabel;
    private readonly HBoxContainer _primarySubRow;
    private readonly Label _primarySubKey;
    private readonly Label _primarySubVal;
    private readonly GridContainer _detailsGrid;
    private bool _expanded;

    public bool IsExpanded => _expanded;

    public CollapsibleStatsCard()
    {
        CustomMinimumSize = new Vector2(232f, 0f);
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, ThemePalette.Border, 1, 8));

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        AddChild(margin);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        margin.AddChild(root);

        // Clickable header covering SCORE title, main value, and optional primary sub-row
        _headerBtn = new Button
        {
            Flat = true,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        var emptyStyle = new StyleBoxEmpty();
        _headerBtn.AddThemeStyleboxOverride("normal", emptyStyle);
        _headerBtn.AddThemeStyleboxOverride("hover", ThemePalette.MakePanelStyle(new Color(1f, 1f, 1f, 0.05f), new Color(1f, 1f, 1f, 0.08f), 0, 6));
        _headerBtn.AddThemeStyleboxOverride("pressed", ThemePalette.MakePanelStyle(new Color(1f, 1f, 1f, 0.09f), new Color(1f, 1f, 1f, 0.12f), 0, 6));
        _headerBtn.AddThemeStyleboxOverride("focus", emptyStyle);

        var headerVBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        headerVBox.AddThemeConstantOverride("separation", 2);

        var titleRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        var titleLbl = new Label
        {
            Text = "SCORE",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        titleLbl.AddThemeFontSizeOverride("font_size", 14);
        titleLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        titleRow.AddChild(titleLbl);

        _chevronLabel = new Label
        {
            Text = "▾",
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _chevronLabel.AddThemeFontSizeOverride("font_size", 18);
        _chevronLabel.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        titleRow.AddChild(_chevronLabel);
        headerVBox.AddChild(titleRow);

        _scoreLabel = new Label
        {
            Text = "0",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _scoreLabel.AddThemeFontSizeOverride("font_size", 28);
        _scoreLabel.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        headerVBox.AddChild(_scoreLabel);

        _primarySubRow = new HBoxContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _primarySubRow.AddThemeConstantOverride("separation", 6);
        _primarySubKey = new Label { Text = "LINES", MouseFilter = MouseFilterEnum.Ignore };
        _primarySubKey.AddThemeFontSizeOverride("font_size", 14);
        _primarySubKey.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        _primarySubRow.AddChild(_primarySubKey);

        _primarySubVal = new Label
        {
            Text = "0 / 40",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _primarySubVal.AddThemeFontSizeOverride("font_size", 18);
        _primarySubVal.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        _primarySubRow.AddChild(_primarySubVal);
        headerVBox.AddChild(_primarySubRow);

        // Measure headerVBox inside _headerBtn cleanly
        headerVBox.SetAnchorsPreset(LayoutPreset.FullRect);
        _headerBtn.CustomMinimumSize = new Vector2(204f, 54f);
        _headerBtn.AddChild(headerVBox);
        _headerBtn.Pressed += () => SetExpanded(!_expanded);
        root.AddChild(_headerBtn);

        _detailsGrid = new GridContainer
        {
            Columns = 2,
            Visible = false,
        };
        _detailsGrid.AddThemeConstantOverride("h_separation", 10);
        _detailsGrid.AddThemeConstantOverride("v_separation", 6);
        root.AddChild(_detailsGrid);
    }

    public Label AddDetailItem(string key, string initialValue, Color valueColor)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 1);

        var k = new Label { Text = key };
        k.AddThemeFontSizeOverride("font_size", 13);
        k.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        box.AddChild(k);

        var v = new Label { Text = initialValue };
        v.AddThemeFontSizeOverride("font_size", 19);
        v.AddThemeColorOverride("font_color", valueColor);
        box.AddChild(v);

        _detailsGrid.AddChild(box);
        return v;
    }

    public void SetScore(long score)
    {
        _scoreLabel.Text = score.ToString("N0");
    }

    public void SetPrimarySub(string? label, string? value)
    {
        if (string.IsNullOrEmpty(label) || value is null)
        {
            _primarySubRow.Visible = false;
            _headerBtn.CustomMinimumSize = new Vector2(204f, 54f);
            return;
        }

        _primarySubKey.Text = label;
        _primarySubVal.Text = value;
        _primarySubRow.Visible = true;
        _headerBtn.CustomMinimumSize = new Vector2(204f, 82f);
    }

    public void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _detailsGrid.Visible = expanded;
        _chevronLabel.Text = expanded ? "▴" : "▾";
    }
}
