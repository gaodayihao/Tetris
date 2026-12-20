using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Practice;
using Tetris.Godot.Audio;
using Tetris.Godot.GameInput;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

/// <summary>
/// 20-level progressive T-Spin practice mode (R17).
/// Level selector (5x4 grid, unlock next after clear, cleared levels replayable)
/// and full gameplay view reusing BoardRenderer, VirtualPad, custom layout, and AudioController.
/// </summary>
public sealed partial class TSpinPracticeController : Control
{
    private SettingsData _settings = null!;
    private RecordsData _records = null!;
    private AudioController _audio = null!;
    private SettingsPanel _settingsPanel = null!;
    private GamepadDetector _gamepadDetector = null!;
    private UnifiedInputController _input = null!;
    private VirtualPad _virtualPad = null!;

    private TSpinPracticeSession? _session;
    private int _currentLevelNumber = 1;
    private bool _inPlay;
    private bool _modalShown;
    private bool _hintVisible;

    // Views
    private Control _selectView = null!;
    private Label _progressLabel = null!;
    private GridContainer _levelGrid = null!;

    private Control _playView = null!;
    private Label _levelTitleLabel = null!;
    private Label _inputModeLabel = null!;
    private VBoxContainer _topLeft = null!;
    private BoardRenderer _boardRenderer = null!;
    private PiecePreviewControl _holdPreview = null!;
    private PiecePreviewControl _nextPreview = null!;
    private GarbageGauge _garbageGauge = null!;
    private Label _goalBadgeLabel = null!;
    private Label _goalTextLabel = null!;
    private Label _piecesLeftLabel = null!;
    private Label _hintLabel = null!;

    // Result / Fail Modals
    private Control _winOverlay = null!;
    private Label _winTitle = null!;
    private Label _winSummary = null!;
    private Button _nextLevelBtn = null!;

    private Control _failOverlay = null!;
    private Label _failBody = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _settings = SettingsStore.Load();
        _records = RecordsStore.Load();

        _audio = new AudioController { Name = "AudioController" };
        AddChild(_audio);
        _audio.ApplySettings(_settings);

        _gamepadDetector = new GamepadDetector { Name = "GamepadDetector" };
        _gamepadDetector.GamepadConnectionChanged += connected =>
        {
            if (!connected)
            {
                _input.ClearGamepadState();
            }

            ApplyInputLayout();
        };
        AddChild(_gamepadDetector);

        _input = new UnifiedInputController { Name = "UnifiedInputController" };
        _input.ApplySettings(_settings);
        _input.DasArr.TryMoveHorizontal = dir => _session is not null && _session.Game.TryMoveHorizontal(dir);
        _input.DasArr.HorizontalMoved += () => _audio.PlaySfx(SfxKind.Move);
        _input.DasArr.DiscreteActionTriggered += OnGameplayAction;
        _input.SystemActionTriggered += OnSystemAction;
        AddChild(_input);

        BuildUi();
        _input.BindVirtualPad(_virtualPad);

        _settingsPanel = new SettingsPanel { Name = "SettingsPanel" };
        _settingsPanel.SettingsChanged += s =>
        {
            _settings = s;
            _audio.ApplySettings(s);
            _input.ApplySettings(s);
            ApplyInputLayout();
        };
        _settingsPanel.Closed += SyncInputEnabled;
        AddChild(_settingsPanel);

        ShowLevelSelect();
    }

    public override void _Process(double delta)
    {
        if (!_inPlay || _session is null || _modalShown || _settingsPanel.Visible || _session.IsCompleted || _session.IsFailed)
        {
            return;
        }

        _input.Tick(delta);
        _session.Game.Tick(delta, _input.DasArr.IsSoftDropHeld, _settings.SoftDropFactor);
        RefreshPlayHud();
    }

    private void ShowLevelSelect()
    {
        _inPlay = false;
        _modalShown = false;
        _selectView.Visible = true;
        _playView.Visible = false;
        _winOverlay.Visible = false;
        _failOverlay.Visible = false;
        _virtualPad.Visible = false;
        _virtualPad.ResetTouches();
        _audio.StopBgm();
        SyncInputEnabled();
        RebuildLevelGrid();
    }

    private void StartLevel(int levelNumber)
    {
        _currentLevelNumber = Math.Clamp(levelNumber, 1, TSpinLevelCatalog.TotalLevels);
        var def = TSpinLevelCatalog.GetLevel(_currentLevelNumber);

        _session = new TSpinPracticeSession(def);
        _session.Game.PieceLocked += OnPieceLocked;
        _session.Completed += OnLevelCompleted;
        _session.Failed += OnLevelFailed;

        _inPlay = true;
        _modalShown = false;
        _hintVisible = false;
        _selectView.Visible = false;
        _playView.Visible = true;
        _winOverlay.Visible = false;
        _failOverlay.Visible = false;
        _input.ResetAll();

        _boardRenderer.BindGame(_session.Game);
        _garbageGauge.UpdateFromQueue(_session.Game.Garbage);

        _levelTitleLabel.Text = $"第 {def.LevelNumber}/{TSpinLevelCatalog.TotalLevels} 关 · {def.Title}";
        _goalBadgeLabel.Text = $"{def.Category}" + (def.AllowHold ? " · 可 Hold" : " · 禁 Hold");
        _goalTextLabel.Text = def.ObjectiveText;
        _hintLabel.Text = $"提示: {def.HintText}";
        _hintLabel.Visible = false;

        ApplyInputLayout();
        SyncInputEnabled();
        RefreshPlayHud();
    }

    private void OnSystemAction(GameInputAction action)
    {
        if (action == GameInputAction.Pause)
        {
            if (_settingsPanel.Visible)
            {
                _settingsPanel.Visible = false;
                SyncInputEnabled();
            }
            else if (_inPlay)
            {
                ShowLevelSelect();
            }
        }
        else if (action == GameInputAction.Restart && _inPlay && !_settingsPanel.Visible)
        {
            StartLevel(_currentLevelNumber);
        }
    }

    private void OnGameplayAction(GameInputAction action)
    {
        if (!_inPlay || _session is null || _modalShown || _settingsPanel.Visible || _session.IsCompleted || _session.IsFailed)
        {
            return;
        }

        switch (action)
        {
            case GameInputAction.SoftDrop:
                if (_session.Game.TrySoftDropStep()) _audio.PlaySfx(SfxKind.SoftDrop);
                break;
            case GameInputAction.HardDrop:
                var before = _session.Game.Active;
                var ghostY = _session.Game.GetGhostY();
                _boardRenderer.NotifyHardDrop(before, ghostY);
                _session.Game.HardDrop();
                _audio.PlaySfx(SfxKind.HardDrop);
                RefreshPlayHud();
                break;
            case GameInputAction.RotateCcw:
                if (_session.Game.TryRotateCcw()) _audio.PlaySfx(SfxKind.Rotate);
                break;
            case GameInputAction.RotateCw:
                if (_session.Game.TryRotateCw()) _audio.PlaySfx(SfxKind.Rotate);
                break;
            case GameInputAction.Rotate180:
                if (_session.Game.TryRotate180()) _audio.PlaySfx(SfxKind.Rotate);
                break;
            case GameInputAction.Hold:
                if (_session.TryHold())
                {
                    _audio.PlaySfx(SfxKind.Hold);
                }

                break;
        }
    }

    private void OnPieceLocked(ClearResult result)
    {
        _boardRenderer.NotifyClear(result);

        if (result.CancelledGarbage > 0)
        {
            _garbageGauge.TriggerCounterFlash(result.CancelledGarbage);
        }

        if (result.TSpin != TSpinKind.None && result.LinesCleared > 0)
        {
            _audio.PlaySfx(SfxKind.TSpin);
        }
        else if (result.LinesCleared == 4)
        {
            _audio.PlaySfx(SfxKind.Tetris);
        }
        else if (result.LinesCleared > 0)
        {
            _audio.PlaySfx(SfxKind.LineClear);
        }
        else
        {
            _audio.PlaySfx(SfxKind.Lock);
        }

        if (result.IsBackToBack) _audio.PlaySfx(SfxKind.BackToBack);
        RefreshPlayHud();
    }

    private void OnLevelCompleted()
    {
        if (_session is null)
        {
            return;
        }

        _modalShown = true;
        _audio.PlaySfx(SfxKind.SprintWin);
        SyncInputEnabled();

        if (_currentLevelNumber > _records.TSpinPracticeClearedCount)
        {
            _records.TSpinPracticeClearedCount = _currentLevelNumber;
            RecordsStore.Save(_records);
        }

        var isAllDone = _currentLevelNumber >= TSpinLevelCatalog.TotalLevels;
        _winTitle.Text = isAllDone ? "全部 20 关通关!" : $"第 {_currentLevelNumber} 关通关!";
        _winSummary.Text = $"{_session.Level.Title}\n{_session.LastSummaryText}";
        _nextLevelBtn.Visible = !isAllDone;
        _winOverlay.Visible = true;
    }

    private void OnLevelFailed(string reason)
    {
        if (_session is null)
        {
            return;
        }

        _modalShown = true;
        _audio.PlaySfx(SfxKind.GameOver);
        SyncInputEnabled();

        _failBody.Text = $"{reason}\n\n提示: {_session.Level.HintText}";
        _failOverlay.Visible = true;
    }

    private void SyncInputEnabled()
    {
        var enabled = _inPlay && !_modalShown && !_settingsPanel.Visible && _session is not null && !_session.IsCompleted && !_session.IsFailed;
        _input.GameplayInputEnabled = enabled;
        _virtualPad.InputEnabled = enabled;
    }

    private void ApplyInputLayout()
    {
        if (!_inPlay)
        {
            _virtualPad.Visible = false;
            return;
        }

        var showPad = _gamepadDetector.ShouldShowVirtualPad(_settings);
        _virtualPad.ApplySettings(_settings);
        _virtualPad.Visible = showPad;
        if (!showPad)
        {
            _virtualPad.ResetTouches();
        }

        _topLeft.OffsetLeft = 24f + _settings.TopLeftOffsetX;
        _topLeft.OffsetRight = 276f + _settings.TopLeftOffsetX;
        _topLeft.OffsetTop = 8f + _settings.TopLeftOffsetY;

        if (_gamepadDetector.HasGamepad)
        {
            _inputModeLabel.Text = "手柄";
            _inputModeLabel.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        }
        else if (showPad)
        {
            _inputModeLabel.Text = "触控";
            _inputModeLabel.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        }
        else
        {
            _inputModeLabel.Text = "键盘";
            _inputModeLabel.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        }
    }

    private void RefreshPlayHud()
    {
        if (_session is null)
        {
            return;
        }

        var holdDimmed = !_session.Level.AllowHold || _session.Game.HoldUsedThisTurn;
        _holdPreview.SetSinglePiece(_session.Game.HoldPiece, holdDimmed);

        Span<PieceType> nextBuf = stackalloc PieceType[TetrisGame.NextPreviewCount];
        _session.CopyRemainingNext(nextBuf, out var nextCount);
        _nextPreview.SetPieces(nextBuf[..nextCount]);

        _garbageGauge.UpdateFromQueue(_session.Game.Garbage);
        _piecesLeftLabel.Text = $"剩余方块: {_session.RemainingPieces} / {_session.TotalPieces}";
    }

    private void RebuildLevelGrid()
    {
        var cleared = Math.Clamp(_records.TSpinPracticeClearedCount, 0, TSpinLevelCatalog.TotalLevels);
        _progressLabel.Text = $"已通关: {cleared} / {TSpinLevelCatalog.TotalLevels}";

        foreach (var child in _levelGrid.GetChildren())
        {
            child.QueueFree();
        }

        for (var i = 0; i < TSpinLevelCatalog.All.Count; i++)
        {
            var lv = TSpinLevelCatalog.All[i];
            var isCleared = lv.LevelNumber <= cleared;
            var isUnlocked = lv.LevelNumber <= cleared + 1;

            var accent = lv.Category switch
            {
                "入门" => ThemePalette.GetPieceColor(PieceType.I),
                "搭顶" or "Hold" => ThemePalette.GetPieceColor(PieceType.L),
                "踢墙" => ThemePalette.CounterCyan,
                "TST" => ThemePalette.GetPieceColor(PieceType.T).Lightened(0.2f),
                "连招" => ThemePalette.AccentGold,
                "大师" => ThemePalette.WarnOrange,
                _ => ThemePalette.DangerRed,
            };

            if (!isUnlocked)
            {
                accent = ThemePalette.Border;
            }

            var btn = new Button
            {
                CustomMinimumSize = new Vector2(0f, 114f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Disabled = !isUnlocked,
                FocusMode = FocusModeEnum.None,
            };
            btn.AddThemeStyleboxOverride("normal", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, accent, isCleared ? 2 : 1, 10));
            btn.AddThemeStyleboxOverride("hover", ThemePalette.MakePanelStyle(ThemePalette.PanelBg.Lightened(0.08f), accent.Lightened(0.2f), 2, 10));
            btn.AddThemeStyleboxOverride("pressed", ThemePalette.MakePanelStyle(ThemePalette.PanelBgDark, Colors.White, 2, 10));
            btn.AddThemeStyleboxOverride("disabled", ThemePalette.MakePanelStyle(ThemePalette.PanelBgDark, ThemePalette.Border with { A = 0.5f }, 1, 10));

            var vb = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            vb.SetAnchorsPreset(LayoutPreset.FullRect);
            vb.AddThemeConstantOverride("separation", 6);
            btn.AddChild(vb);

            var topRow = new Label
            {
                Text = $"Lv.{lv.LevelNumber} · {lv.Category}",
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            topRow.AddThemeFontSizeOverride("font_size", 15);
            topRow.AddThemeColorOverride("font_color", isUnlocked ? accent.Lightened(0.15f) : ThemePalette.TextMuted);
            vb.AddChild(topRow);

            var nameLbl = new Label
            {
                Text = lv.Title,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 17);
            nameLbl.AddThemeColorOverride("font_color", isUnlocked ? ThemePalette.TextPrimary : ThemePalette.TextMuted);
            vb.AddChild(nameLbl);

            var statusLbl = new Label
            {
                Text = isCleared ? "✓ 已通关 (可重玩)" : (isUnlocked ? "可挑战" : "未解锁"),
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            statusLbl.AddThemeFontSizeOverride("font_size", 13);
            statusLbl.AddThemeColorOverride("font_color", isCleared ? ThemePalette.AccentGold : (isUnlocked ? ThemePalette.CounterCyan : ThemePalette.TextMuted));
            vb.AddChild(statusLbl);

            var targetLv = lv.LevelNumber;
            btn.Pressed += () =>
            {
                _audio.PlaySfx(SfxKind.UiClick);
                StartLevel(targetLv);
            };
            _levelGrid.AddChild(btn);
        }
    }

    private void BuildUi()
    {
        var bg = new ColorRect { Color = ThemePalette.Background };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        BuildSelectView();
        BuildPlayView();
        BuildModals();
    }

    private void BuildSelectView()
    {
        _selectView = new VBoxContainer();
        _selectView.SetAnchorsPreset(LayoutPreset.FullRect);
        ((VBoxContainer)_selectView).AddThemeConstantOverride("separation", 12);
        AddChild(_selectView);

        var topMargin = new MarginContainer();
        topMargin.AddThemeConstantOverride("margin_left", 24);
        topMargin.AddThemeConstantOverride("margin_right", 24);
        topMargin.AddThemeConstantOverride("margin_top", 14);
        topMargin.AddThemeConstantOverride("margin_bottom", 4);
        _selectView.AddChild(topMargin);

        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 16);
        topMargin.AddChild(topBar);

        var backBtn = ThemePalette.MakeStyledButton("返回主菜单", ThemePalette.TextMuted, 18);
        backBtn.CustomMinimumSize = new Vector2(142f, 44f);
        backBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
        };
        topBar.AddChild(backBtn);

        var title = new Label
        {
            Text = "T-Spin 20 关阶梯练习",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 28);
        title.AddThemeColorOverride("font_color", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.25f));
        topBar.AddChild(title);

        _progressLabel = new Label
        {
            Text = "已通关: 0 / 20",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _progressLabel.AddThemeFontSizeOverride("font_size", 19);
        _progressLabel.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        topBar.AddChild(_progressLabel);

        var bodyMargin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        bodyMargin.AddThemeConstantOverride("margin_left", 32);
        bodyMargin.AddThemeConstantOverride("margin_right", 32);
        bodyMargin.AddThemeConstantOverride("margin_top", 8);
        bodyMargin.AddThemeConstantOverride("margin_bottom", 20);
        _selectView.AddChild(bodyMargin);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        bodyMargin.AddChild(scroll);

        _levelGrid = new GridContainer
        {
            Columns = 5,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _levelGrid.AddThemeConstantOverride("h_separation", 14);
        _levelGrid.AddThemeConstantOverride("v_separation", 14);
        scroll.AddChild(_levelGrid);
    }

    private void BuildPlayView()
    {
        var root = new VBoxContainer { Visible = false };
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);
        _playView = root;

        var topMargin = new MarginContainer();
        topMargin.AddThemeConstantOverride("margin_left", 24);
        topMargin.AddThemeConstantOverride("margin_right", 24);
        topMargin.AddThemeConstantOverride("margin_top", 10);
        topMargin.AddThemeConstantOverride("margin_bottom", 4);
        root.AddChild(topMargin);

        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 12);
        topMargin.AddChild(topBar);

        var backBtn = ThemePalette.MakeStyledButton("选关", ThemePalette.TextMuted, 18);
        backBtn.CustomMinimumSize = new Vector2(88f, 42f);
        backBtn.Pressed += ShowLevelSelect;
        topBar.AddChild(backBtn);

        _levelTitleLabel = new Label
        {
            Text = "第 1/20 关",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _levelTitleLabel.AddThemeFontSizeOverride("font_size", 23);
        _levelTitleLabel.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        topBar.AddChild(_levelTitleLabel);

        _inputModeLabel = new Label
        {
            Text = "键盘",
            CustomMinimumSize = new Vector2(74f, 0f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _inputModeLabel.AddThemeFontSizeOverride("font_size", 16);
        _inputModeLabel.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        topBar.AddChild(_inputModeLabel);

        var hintBtn = ThemePalette.MakeStyledButton("提示", ThemePalette.AccentGold, 18);
        hintBtn.CustomMinimumSize = new Vector2(84f, 42f);
        hintBtn.Pressed += () =>
        {
            _hintVisible = !_hintVisible;
            _hintLabel.Visible = _hintVisible;
        };
        topBar.AddChild(hintBtn);

        var retryBtn = ThemePalette.MakeStyledButton("重开", ThemePalette.WarnOrange, 18);
        retryBtn.CustomMinimumSize = new Vector2(84f, 42f);
        retryBtn.Pressed += () => StartLevel(_currentLevelNumber);
        topBar.AddChild(retryBtn);

        var settingsBtn = ThemePalette.MakeStyledButton("设置", ThemePalette.BorderAccent, 18);
        settingsBtn.CustomMinimumSize = new Vector2(84f, 42f);
        settingsBtn.Pressed += () =>
        {
            _settingsPanel.Open(_settings);
            SyncInputEnabled();
        };
        topBar.AddChild(settingsBtn);

        var playArea = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(playArea);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        center.MouseFilter = MouseFilterEnum.Ignore;
        playArea.AddChild(center);

        var playRow = new HBoxContainer();
        playRow.AddThemeConstantOverride("separation", 12);
        center.AddChild(playRow);

        _garbageGauge = new GarbageGauge { CustomMinimumSize = new Vector2(36f, 624f) };
        playRow.AddChild(_garbageGauge);

        _boardRenderer = new BoardRenderer { CustomMinimumSize = new Vector2(344f, 648f) };
        playRow.AddChild(_boardRenderer);

        _nextPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(136f, 380f),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _nextPreview.Configure("NEXT", 20f);
        playRow.AddChild(_nextPreview);

        // Top-Left: Hold + Objective Card
        _topLeft = new VBoxContainer
        {
            OffsetLeft = 24f,
            OffsetTop = 8f,
            OffsetRight = 276f,
        };
        _topLeft.AddThemeConstantOverride("separation", 10);
        playArea.AddChild(_topLeft);

        _holdPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(130f, 114f),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        _holdPreview.Configure("HOLD", 22f);
        _topLeft.AddChild(_holdPreview);

        var objPanel = new PanelContainer { CustomMinimumSize = new Vector2(246f, 0f) };
        objPanel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, ThemePalette.Border, 1, 10));
        var objMargin = new MarginContainer();
        objMargin.AddThemeConstantOverride("margin_left", 14);
        objMargin.AddThemeConstantOverride("margin_right", 14);
        objMargin.AddThemeConstantOverride("margin_top", 10);
        objMargin.AddThemeConstantOverride("margin_bottom", 10);
        objPanel.AddChild(objMargin);

        var ov = new VBoxContainer();
        ov.AddThemeConstantOverride("separation", 6);
        objMargin.AddChild(ov);

        _goalBadgeLabel = new Label { Text = "入门" };
        _goalBadgeLabel.AddThemeFontSizeOverride("font_size", 14);
        _goalBadgeLabel.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        ov.AddChild(_goalBadgeLabel);

        _goalTextLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _goalTextLabel.AddThemeFontSizeOverride("font_size", 17);
        _goalTextLabel.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        ov.AddChild(_goalTextLabel);

        _piecesLeftLabel = new Label { Text = "剩余方块: 1 / 1" };
        _piecesLeftLabel.AddThemeFontSizeOverride("font_size", 15);
        _piecesLeftLabel.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        ov.AddChild(_piecesLeftLabel);

        _hintLabel = new Label
        {
            Text = "",
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _hintLabel.AddThemeFontSizeOverride("font_size", 15);
        _hintLabel.AddThemeColorOverride("font_color", ThemePalette.WarnYellow);
        ov.AddChild(_hintLabel);
        _topLeft.AddChild(objPanel);

        _virtualPad = new VirtualPad { Name = "VirtualPad", Visible = false };
        AddChild(_virtualPad);
    }

    private void BuildModals()
    {
        // Win Modal
        _winOverlay = MakeOverlayBase(ThemePalette.AccentGold, out var winBox, out _winTitle, "通关!");
        _winSummary = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _winSummary.AddThemeFontSizeOverride("font_size", 22);
        _winSummary.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        winBox.AddChild(_winSummary);

        var winBtnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        winBtnRow.AddThemeConstantOverride("separation", 18);
        winBox.AddChild(winBtnRow);

        _nextLevelBtn = ThemePalette.MakeStyledButton("下一关", ThemePalette.GetPieceColor(PieceType.I), 23);
        _nextLevelBtn.CustomMinimumSize = new Vector2(180f, 56f);
        _nextLevelBtn.Pressed += () => StartLevel(_currentLevelNumber + 1);
        winBtnRow.AddChild(_nextLevelBtn);

        var replayBtn = ThemePalette.MakeStyledButton("再练一次", ThemePalette.CounterCyan, 21);
        replayBtn.CustomMinimumSize = new Vector2(170f, 56f);
        replayBtn.Pressed += () => StartLevel(_currentLevelNumber);
        winBtnRow.AddChild(replayBtn);

        var winBackBtn = ThemePalette.MakeStyledButton("选关", ThemePalette.TextMuted, 20);
        winBackBtn.CustomMinimumSize = new Vector2(140f, 56f);
        winBackBtn.Pressed += ShowLevelSelect;
        winBtnRow.AddChild(winBackBtn);

        // Fail Modal
        _failOverlay = MakeOverlayBase(ThemePalette.DangerRed, out var failBox, out _, "未过关");
        _failBody = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _failBody.AddThemeFontSizeOverride("font_size", 21);
        _failBody.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        failBox.AddChild(_failBody);

        var failBtnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        failBtnRow.AddThemeConstantOverride("separation", 20);
        failBox.AddChild(failBtnRow);

        var retryFailBtn = ThemePalette.MakeStyledButton("重试本关 (R)", ThemePalette.WarnOrange, 23);
        retryFailBtn.CustomMinimumSize = new Vector2(220f, 56f);
        retryFailBtn.Pressed += () => StartLevel(_currentLevelNumber);
        failBtnRow.AddChild(retryFailBtn);

        var failBackBtn = ThemePalette.MakeStyledButton("返回选关", ThemePalette.TextMuted, 21);
        failBackBtn.CustomMinimumSize = new Vector2(170f, 56f);
        failBackBtn.Pressed += ShowLevelSelect;
        failBtnRow.AddChild(failBackBtn);
    }

    private Control MakeOverlayBase(Color accent, out VBoxContainer box, out Label titleLbl, string title)
    {
        var overlay = new Control { Visible = false };
        overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(overlay);

        var dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.74f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(dim);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(680f, 420f) };
        panel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, accent, 2, 16));
        center.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 36);
        margin.AddThemeConstantOverride("margin_right", 36);
        margin.AddThemeConstantOverride("margin_top", 28);
        margin.AddThemeConstantOverride("margin_bottom", 28);
        panel.AddChild(margin);

        box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 20);
        margin.AddChild(box);

        titleLbl = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        titleLbl.AddThemeFontSizeOverride("font_size", 36);
        titleLbl.AddThemeColorOverride("font_color", accent);
        box.AddChild(titleLbl);

        return overlay;
    }
}
