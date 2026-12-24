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

    // Animated demo playback state
    private readonly record struct DemoMicroStep(
        DemoAction Action,
        string Caption,
        int LogicalIndex,
        int LogicalTotal,
        float PreWait,
        float PostWait);

    private readonly List<DemoMicroStep> _demoQueue = [];
    private bool _isDemoPlaying;
    private int _demoIndex;
    private double _demoTimer;
    private bool _demoActionExecuted;
    private bool _demoInitialWait;
    private double _postDemoBannerTimer;

    // Views
    private Control _selectView = null!;
    private Label _progressLabel = null!;
    private GridContainer _levelGrid = null!;

    private Control _playView = null!;
    private Label _levelTitleLabel = null!;
    private Label _inputModeLabel = null!;
    private Button _demoBtn = null!;
    private PanelContainer _demoBanner = null!;
    private Label _demoCaptionLabel = null!;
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
    private PanelContainer _winPanel = null!;
    private PanelContainer _failPanel = null!;
    private TextureRect _bgRect = null!;
    private Label _failBody = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _settings = SettingsStore.Load();
        _records = RecordsStore.Load();
        ArcadeTheme.ApplySettings(_settings);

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
            ArcadeTheme.ApplySettings(s);
            _audio.ApplySettings(s);
            _input.ApplySettings(s);
            ArcadeTheme.UpdateBackgroundShader(_bgRect, 0f);
            _boardRenderer.QueueRedraw();
            _holdPreview.QueueRedraw();
            _nextPreview.QueueRedraw();
            ApplyInputLayout();
        };
        _settingsPanel.Closed += SyncInputEnabled;
        AddChild(_settingsPanel);

        ShowLevelSelect();
    }

    public override void _Process(double delta)
    {
        if (!_inPlay || _session is null || _settingsPanel.Visible)
        {
            return;
        }

        if (_isDemoPlaying)
        {
            TickDemo(delta);
            return;
        }

        if (_postDemoBannerTimer > 0.0)
        {
            _postDemoBannerTimer -= delta;
            if (_postDemoBannerTimer <= 0.0)
            {
                _postDemoBannerTimer = 0.0;
                _demoBanner.Visible = false;
            }
        }

        if (_modalShown || _session.IsCompleted || _session.IsFailed)
        {
            return;
        }

        _input.Tick(delta);
        _session.Game.Tick(delta, _input.DasArr.IsSoftDropHeld, _settings.SoftDropFactor);
        RefreshPlayHud();
    }

    private void ShowLevelSelect()
    {
        StopDemo(resetBoard: false);
        _inPlay = false;
        _modalShown = false;
        _selectView.Visible = true;
        _playView.Visible = false;
        _winOverlay.Visible = false;
        _failOverlay.Visible = false;
        _virtualPad.Visible = false;
        _virtualPad.SetDemoHighlight(null);
        _virtualPad.ResetTouches();
        _audio.StopBgm();
        SyncInputEnabled();
        RebuildLevelGrid();
    }

    private void StartLevel(int levelNumber, bool clearBanner = true)
    {
        _isDemoPlaying = false;
        _demoQueue.Clear();
        _virtualPad.SetDemoHighlight(null);
        if (clearBanner)
        {
            _postDemoBannerTimer = 0.0;
            _demoBanner.Visible = false;
        }

        _demoBtn.Text = "看演示";

        _currentLevelNumber = Math.Clamp(levelNumber, 1, TSpinLevelCatalog.TotalLevels);
        var def = TSpinLevelCatalog.GetLevel(_currentLevelNumber);

        _session = new TSpinPracticeSession(def);
        _session.Game.PieceLocked += OnPieceLocked;
        _session.Completed += OnLevelCompleted;
        _session.Failed += OnLevelFailed;

        _inPlay = true;
        _modalShown = false;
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
        _hintLabel.Visible = true;

        ApplyInputLayout();
        SyncInputEnabled();
        RefreshPlayHud();
    }

    private void ToggleDemo()
    {
        if (!_inPlay || _settingsPanel.Visible)
        {
            return;
        }

        if (_isDemoPlaying)
        {
            StopDemo(resetBoard: true);
        }
        else
        {
            StartDemo();
        }
    }

    private void StartDemo()
    {
        var def = TSpinLevelCatalog.GetLevel(_currentLevelNumber);
        if (def.SolutionSteps is null || def.SolutionSteps.Length == 0)
        {
            return;
        }

        StartLevel(_currentLevelNumber, clearBanner: false);
        _isDemoPlaying = true;
        _demoQueue.Clear();
        _demoIndex = 0;
        _demoTimer = 0.0;
        _demoActionExecuted = false;
        _demoInitialWait = true;
        _postDemoBannerTimer = 0.0;

        var totalLogical = def.SolutionSteps.Length;
        for (var i = 0; i < totalLogical; i++)
        {
            var step = def.SolutionSteps[i];
            var caption = string.IsNullOrWhiteSpace(step.Caption) ? FormatDemoAction(step.Action) : step.Caption;
            var (preWait, postWait) = step.Action switch
            {
                DemoAction.SoftDrop => (0.0f, 0.065f),
                DemoAction.MoveLeft or DemoAction.MoveRight => (0.06f, 0.20f),
                DemoAction.HardDrop => (0.25f, 1.40f),
                _ => (0.25f, 0.55f),
            };

            for (var c = 0; c < step.Count; c++)
            {
                _demoQueue.Add(new DemoMicroStep(step.Action, caption, i + 1, totalLogical, preWait, postWait));
            }
        }

        _demoBtn.Text = "停止演示";
        _demoCaptionLabel.Text = "演示准备中: 请看方块和右下角按键高亮";
        _demoBanner.Visible = true;
        _virtualPad.SetDemoHighlight(null);
        SyncInputEnabled();
    }

    private void StopDemo(bool resetBoard, bool showFinishedBanner = false)
    {
        var wasPlaying = _isDemoPlaying;
        _isDemoPlaying = false;
        _demoQueue.Clear();
        _virtualPad.SetDemoHighlight(null);
        _demoBtn.Text = "看演示";

        if (resetBoard && wasPlaying && _inPlay)
        {
            StartLevel(_currentLevelNumber, clearBanner: !showFinishedBanner);
        }

        if (showFinishedBanner)
        {
            _demoCaptionLabel.Text = "演示完成, 现在轮到你了!";
            _demoBanner.Visible = true;
            _postDemoBannerTimer = 2.8;
        }
        else if (!resetBoard)
        {
            _postDemoBannerTimer = 0.0;
            _demoBanner.Visible = false;
        }

        SyncInputEnabled();
    }

    private void TickDemo(double delta)
    {
        if (_session is null || _demoIndex >= _demoQueue.Count)
        {
            StopDemo(resetBoard: true, showFinishedBanner: true);
            return;
        }

        _demoTimer += delta;

        if (_demoInitialWait)
        {
            if (_demoTimer < 0.45)
            {
                return;
            }

            _demoInitialWait = false;
            _demoTimer = 0.0;
        }

        var step = _demoQueue[_demoIndex];
        var padAction = MapDemoAction(step.Action);

        if (!_demoActionExecuted)
        {
            _demoCaptionLabel.Text = $"演示 ({step.LogicalIndex}/{step.LogicalTotal}): {step.Caption}";
            _virtualPad.SetDemoHighlight(padAction);

            if (_demoTimer < step.PreWait)
            {
                return;
            }

            ExecuteDemoStep(step.Action);
            _demoActionExecuted = true;
            _demoTimer = 0.0;
            return;
        }

        if (step.Action != DemoAction.SoftDrop && _demoTimer > 0.18)
        {
            _virtualPad.SetDemoHighlight(null);
        }

        if (_demoTimer >= step.PostWait)
        {
            _demoIndex++;
            _demoActionExecuted = false;
            _demoTimer = 0.0;
            if (_demoIndex >= _demoQueue.Count)
            {
                StopDemo(resetBoard: true, showFinishedBanner: true);
            }
        }
    }

    private void ExecuteDemoStep(DemoAction action)
    {
        if (_session is null)
        {
            return;
        }

        if (action == DemoAction.HardDrop)
        {
            var before = _session.Game.Active;
            var ghostY = _session.Game.GetGhostY();
            _boardRenderer.NotifyHardDrop(before, ghostY);
            _session.ExecuteDemoAction(action);
            _audio.PlaySfx(SfxKind.HardDrop);
            RefreshPlayHud();
            return;
        }

        if (!_session.ExecuteDemoAction(action))
        {
            return;
        }

        switch (action)
        {
            case DemoAction.MoveLeft:
            case DemoAction.MoveRight:
                _audio.PlaySfx(SfxKind.Move);
                break;
            case DemoAction.SoftDrop:
                _audio.PlaySfx(SfxKind.SoftDrop);
                break;
            case DemoAction.RotateCw:
            case DemoAction.RotateCcw:
            case DemoAction.Rotate180:
                _audio.PlaySfx(SfxKind.Rotate);
                break;
            case DemoAction.Hold:
                _audio.PlaySfx(SfxKind.Hold);
                break;
        }

        RefreshPlayHud();
    }

    private static GameInputAction MapDemoAction(DemoAction action) => action switch
    {
        DemoAction.MoveLeft => GameInputAction.MoveLeft,
        DemoAction.MoveRight => GameInputAction.MoveRight,
        DemoAction.SoftDrop => GameInputAction.SoftDrop,
        DemoAction.HardDrop => GameInputAction.HardDrop,
        DemoAction.RotateCw => GameInputAction.RotateCw,
        DemoAction.RotateCcw => GameInputAction.RotateCcw,
        DemoAction.Rotate180 => GameInputAction.Rotate180,
        DemoAction.Hold => GameInputAction.Hold,
        _ => GameInputAction.SoftDrop,
    };

    private static string FormatDemoAction(DemoAction action) => action switch
    {
        DemoAction.MoveLeft => "左移",
        DemoAction.MoveRight => "右移",
        DemoAction.SoftDrop => "软降",
        DemoAction.HardDrop => "硬降",
        DemoAction.RotateCw => "顺时针旋转",
        DemoAction.RotateCcw => "逆时针旋转",
        DemoAction.Rotate180 => "180 度旋转",
        DemoAction.Hold => "暂存",
        _ => string.Empty,
    };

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
        if (_session is null || _isDemoPlaying)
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
        _winTitle.Text = isAllDone ? $"全部 {TSpinLevelCatalog.TotalLevels} 关通关!" : $"第 {_currentLevelNumber} 关通关!";
        _winSummary.Text = $"{_session.Level.Title}\n{_session.LastSummaryText}";
        _nextLevelBtn.Visible = !isAllDone;
        _winOverlay.Visible = true;
        ArcadeTheme.AnimateModalPopIn(_winPanel);
    }

    private void OnLevelFailed(string reason)
    {
        if (_session is null || _isDemoPlaying)
        {
            return;
        }

        _modalShown = true;
        _audio.PlaySfx(SfxKind.GameOver);
        SyncInputEnabled();

        _failBody.Text = $"{reason}\n\n提示: {_session.Level.HintText}";
        _failOverlay.Visible = true;
        ArcadeTheme.AnimateModalPopIn(_failPanel);
    }

    private void SyncInputEnabled()
    {
        var enabled = _inPlay && !_isDemoPlaying && !_modalShown && !_settingsPanel.Visible && _session is not null && !_session.IsCompleted && !_session.IsFailed;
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
                "构型" => ThemePalette.GetPieceColor(PieceType.S),
                "搭槽" => ThemePalette.GetPieceColor(PieceType.J).Lightened(0.25f),
                "定式" => ThemePalette.CounterCyan.Lightened(0.15f),
                "连构" => ThemePalette.WarnYellow,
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
        _bgRect = ArcadeTheme.CreateArcadeBackground(isGameplay: true);
        AddChild(_bgRect);

        BuildSelectView();
        BuildPlayView();
        BuildModals();
    }

    private void BuildSelectView()
    {
        _selectView = new VBoxContainer();
        _selectView.SetAnchorsPreset(LayoutPreset.FullRect);
        ((VBoxContainer)_selectView).AddThemeConstantOverride("separation", 10);
        AddChild(_selectView);

        var topStrip = new PanelContainer();
        topStrip.AddThemeStyleboxOverride("panel", ThemePalette.MakeFlatPanelStyle(Color.Color8(14, 18, 48, 178), ThemePalette.BorderAccent with { A = 0.28f }, 1, 0));
        _selectView.AddChild(topStrip);

        var topMargin = new MarginContainer();
        topMargin.AddThemeConstantOverride("margin_left", 24);
        topMargin.AddThemeConstantOverride("margin_right", 24);
        topMargin.AddThemeConstantOverride("margin_top", 10);
        topMargin.AddThemeConstantOverride("margin_bottom", 10);
        topStrip.AddChild(topMargin);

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
            Text = $"T-Spin {TSpinLevelCatalog.TotalLevels} 关阶梯练习",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(title, 28, ThemePalette.GetPieceColor(PieceType.T).Lightened(0.28f), outlineSize: 4);
        topBar.AddChild(title);

        _progressLabel = new Label
        {
            Text = $"已通关: 0 / {TSpinLevelCatalog.TotalLevels}",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_progressLabel, 20, ThemePalette.AccentGold, outlineSize: 3);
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

        var topStrip = new PanelContainer();
        topStrip.AddThemeStyleboxOverride("panel", ThemePalette.MakeFlatPanelStyle(Color.Color8(14, 18, 48, 175), ThemePalette.BorderAccent with { A = 0.28f }, 1, 0));
        root.AddChild(topStrip);

        var topMargin = new MarginContainer();
        topMargin.AddThemeConstantOverride("margin_left", 24);
        topMargin.AddThemeConstantOverride("margin_right", 24);
        topMargin.AddThemeConstantOverride("margin_top", 8);
        topMargin.AddThemeConstantOverride("margin_bottom", 8);
        topStrip.AddChild(topMargin);

        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 12);
        topMargin.AddChild(topBar);

        var backBtn = ThemePalette.MakeStyledButton("选关", ThemePalette.TextMuted, 18);
        backBtn.CustomMinimumSize = new Vector2(88f, 42f);
        backBtn.Pressed += ShowLevelSelect;
        topBar.AddChild(backBtn);

        _levelTitleLabel = new Label
        {
            Text = $"第 1/{TSpinLevelCatalog.TotalLevels} 关",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_levelTitleLabel, 24, Colors.White, outlineSize: 4);
        topBar.AddChild(_levelTitleLabel);

        _inputModeLabel = new Label
        {
            Text = "键盘",
            CustomMinimumSize = new Vector2(74f, 0f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_inputModeLabel, 16, ThemePalette.TextMuted, outlineSize: 2);
        topBar.AddChild(_inputModeLabel);

        _demoBtn = ThemePalette.MakeStyledButton("看演示", ThemePalette.AccentGold, 18);
        _demoBtn.CustomMinimumSize = new Vector2(106f, 42f);
        _demoBtn.Pressed += ToggleDemo;
        topBar.AddChild(_demoBtn);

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

        _holdPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(126f, 114f),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _holdPreview.Configure("HOLD", 22f);
        playRow.AddChild(_holdPreview);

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

        // Top-Left: Objective Card
        _topLeft = new VBoxContainer
        {
            OffsetLeft = 24f,
            OffsetTop = 8f,
            OffsetRight = 276f,
        };
        _topLeft.AddThemeConstantOverride("separation", 10);
        playArea.AddChild(_topLeft);

        var objPanel = new PanelContainer { CustomMinimumSize = new Vector2(246f, 0f) };
        objPanel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 12, contentPadY: 10));
        var objMargin = new MarginContainer();
        objMargin.AddThemeConstantOverride("margin_left", 8);
        objMargin.AddThemeConstantOverride("margin_right", 8);
        objMargin.AddThemeConstantOverride("margin_top", 6);
        objMargin.AddThemeConstantOverride("margin_bottom", 6);
        objPanel.AddChild(objMargin);

        var ov = new VBoxContainer();
        ov.AddThemeConstantOverride("separation", 6);
        objMargin.AddChild(ov);

        _goalBadgeLabel = new Label { Text = "入门" };
        ArcadeTheme.ApplyArcadeTextStyle(_goalBadgeLabel, 14, ThemePalette.AccentGold, outlineSize: 2);
        ov.AddChild(_goalBadgeLabel);

        _goalTextLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_goalTextLabel, 17, Colors.White, outlineSize: 3);
        ov.AddChild(_goalTextLabel);

        _piecesLeftLabel = new Label { Text = "剩余方块: 1 / 1" };
        ArcadeTheme.ApplyArcadeTextStyle(_piecesLeftLabel, 15, ThemePalette.CounterCyan, outlineSize: 2);
        ov.AddChild(_piecesLeftLabel);

        _hintLabel = new Label
        {
            Text = "",
            Visible = true,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_hintLabel, 15, ThemePalette.WarnYellow, outlineSize: 2);
        ov.AddChild(_hintLabel);
        _topLeft.AddChild(objPanel);

        // Prominent gold-bordered demo caption banner (top-center inside play area, never blocks bottom setups)
        _demoBanner = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -260f,
            OffsetRight = 260f,
            OffsetTop = 18f,
            OffsetBottom = 72f,
            GrowHorizontal = GrowDirection.Both,
        };
        _demoBanner.AddThemeStyleboxOverride(
            "panel",
            ThemePalette.MakeFlatPanelStyle(Color.Color8(14, 18, 48, 232), ThemePalette.AccentGold, 2, 12));
        var demoBannerMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        demoBannerMargin.AddThemeConstantOverride("margin_left", 18);
        demoBannerMargin.AddThemeConstantOverride("margin_right", 18);
        demoBannerMargin.AddThemeConstantOverride("margin_top", 8);
        demoBannerMargin.AddThemeConstantOverride("margin_bottom", 8);
        _demoBanner.AddChild(demoBannerMargin);

        _demoCaptionLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _demoCaptionLabel.AddThemeFontSizeOverride("font_size", 20);
        _demoCaptionLabel.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        demoBannerMargin.AddChild(_demoCaptionLabel);
        playArea.AddChild(_demoBanner);

        _virtualPad = new VirtualPad { Name = "VirtualPad", Visible = false };
        AddChild(_virtualPad);
    }

    private void BuildModals()
    {
        // Win Modal
        _winOverlay = MakeOverlayBase(ThemePalette.AccentGold, out var winBox, out _winPanel, out _winTitle, "通关!", "clear");
        _winSummary = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_winSummary, 22, Colors.White, outlineSize: 3);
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
        _failOverlay = MakeOverlayBase(ThemePalette.DangerRed, out var failBox, out _failPanel, out _, "未过关", "ko");
        _failBody = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_failBody, 21, Colors.White, outlineSize: 3);
        failBox.AddChild(_failBody);

        var failBtnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        failBtnRow.AddThemeConstantOverride("separation", 20);
        failBox.AddChild(failBtnRow);

        var retryFailBtn = ThemePalette.MakeStyledButton("重试本关 (R)", ThemePalette.WarnOrange, 23);
        retryFailBtn.CustomMinimumSize = new Vector2(200f, 56f);
        retryFailBtn.Pressed += () => StartLevel(_currentLevelNumber);
        failBtnRow.AddChild(retryFailBtn);

        var demoFailBtn = ThemePalette.MakeStyledButton("看演示", ThemePalette.AccentGold, 22);
        demoFailBtn.CustomMinimumSize = new Vector2(150f, 56f);
        demoFailBtn.Pressed += StartDemo;
        failBtnRow.AddChild(demoFailBtn);

        var failBackBtn = ThemePalette.MakeStyledButton("返回选关", ThemePalette.TextMuted, 21);
        failBackBtn.CustomMinimumSize = new Vector2(160f, 56f);
        failBackBtn.Pressed += ShowLevelSelect;
        failBtnRow.AddChild(failBackBtn);
    }

    private Control MakeOverlayBase(Color accent, out VBoxContainer box, out PanelContainer panel, out Label titleLbl, string title, string badgeKey)
    {
        var overlay = new Control { Visible = false };
        overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(overlay);

        var dim = new ColorRect { Color = new Color(0.03f, 0.04f, 0.14f, 0.74f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(dim);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(center);

        panel = new PanelContainer { CustomMinimumSize = new Vector2(680f, 440f) };
        panel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 16, contentPadY: 16));
        center.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_right", 28);
        margin.AddThemeConstantOverride("margin_top", 22);
        margin.AddThemeConstantOverride("margin_bottom", 22);
        panel.AddChild(margin);

        box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 16);
        margin.AddChild(box);

        var badgeTex = ArcadeTheme.GetResultBadge(badgeKey);
        if (badgeTex is not null)
        {
            box.AddChild(new TextureRect
            {
                Texture = badgeTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(0f, 108f),
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }

        titleLbl = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(titleLbl, 34, accent, outlineSize: 5);
        box.AddChild(titleLbl);

        return overlay;
    }
}
