using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;
using Tetris.Godot.Audio;
using Tetris.Godot.GameInput;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

public sealed partial class SinglePlayerController : Control
{
    private SettingsData _settings = null!;
    private RecordsData _records = null!;
    private AudioController _audio = null!;
    private SettingsPanel _settingsPanel = null!;
    private GamepadDetector _gamepadDetector = null!;
    private UnifiedInputController _input = null!;
    private VirtualPad _virtualPad = null!;

    private TetrisGame _game = null!;
    private HBoxContainer _playRow = null!;
    private VBoxContainer _topLeft = null!;
    private CollapsibleStatsCard _statsCard = null!;
    private BoardRenderer _boardRenderer = null!;
    private PiecePreviewControl _holdPreview = null!;
    private PiecePreviewControl _nextPreview = null!;
    private GarbageGauge _garbageGauge = null!;

    private Label _modeTitle = null!;
    private Label _inputModeLabel = null!;
    private Label _timerLabel = null!;
    private Label _levelVal = null!;
    private Label _linesVal = null!;
    private Label _ppsVal = null!;
    private Label _tspinVal = null!;
    private Label _comboVal = null!;
    private Label _bestVal = null!;

    private Control _pauseOverlay = null!;
    private PanelContainer _pausePanel = null!;
    private Control _resultOverlay = null!;
    private PanelContainer _resultPanel = null!;
    private TextureRect _resultBadgeRect = null!;
    private TextureRect _bgRect = null!;
    private Label _resultTitle = null!;
    private Label _resultBody = null!;

    private bool _paused;
    private bool _resultShown;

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
        _input.DasArr.TryMoveHorizontal = dir => _game.TryMoveHorizontal(dir);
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
            ArcadeTheme.UpdateBackgroundShader(_bgRect, GetNormalizedDangerLevel());
            _boardRenderer.QueueRedraw();
            _holdPreview.QueueRedraw();
            _nextPreview.QueueRedraw();
            ApplyInputLayout();
        };
        _settingsPanel.Closed += () =>
        {
            if (!_resultShown && _paused)
            {
                _pauseOverlay.Visible = true;
            }

            SyncInputEnabled();
        };
        AddChild(_settingsPanel);

        ApplyInputLayout();
        StartNewGame(GameSessionArgs.PendingMode);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || key.Echo || !key.Pressed)
        {
            return;
        }

        if (_paused || _resultShown || _settingsPanel.Visible)
        {
            return;
        }

        if (key.Keycode == Key.F9)
        {
            // Debug key to test R12 gauge, R13 rise, and R15 danger red glow
            var hole = (int)(SeedHelper.CreateSeed() % 10u);
            _game.ReceiveGarbage(4, hole);
            _garbageGauge.TriggerIncomingFlash();
            _audio.PlaySfx(SfxKind.GarbageWarn);
        }
    }

    private void OnSystemAction(GameInputAction action)
    {
        if (action == GameInputAction.Pause)
        {
            if (_settingsPanel.Visible)
            {
                _settingsPanel.Visible = false;
                if (!_resultShown && _paused)
                {
                    _pauseOverlay.Visible = true;
                }

                SyncInputEnabled();
                return;
            }

            if (!_resultShown)
            {
                TogglePause();
            }
        }
        else if (action == GameInputAction.Restart && !_settingsPanel.Visible)
        {
            StartNewGame(_game.Mode);
        }
    }

    private void OnGameplayAction(GameInputAction action)
    {
        if (_paused || _resultShown || _settingsPanel.Visible)
        {
            return;
        }

        if (_game.IsGameOver)
        {
            if (!_resultShown)
            {
                RefreshHud();
                ShowResult();
            }

            return;
        }

        switch (action)
        {
            case GameInputAction.SoftDrop:
                if (_game.TrySoftDropStep()) _audio.PlaySfx(SfxKind.SoftDrop);
                break;
            case GameInputAction.HardDrop:
                ExecuteHardDrop();
                break;
            case GameInputAction.RotateCcw:
                if (_game.TryRotateCcw()) _audio.PlaySfx(SfxKind.Rotate);
                break;
            case GameInputAction.RotateCw:
                if (_game.TryRotateCw()) _audio.PlaySfx(SfxKind.Rotate);
                break;
            case GameInputAction.Rotate180:
                if (_game.TryRotate180()) _audio.PlaySfx(SfxKind.Rotate);
                break;
            case GameInputAction.Hold:
                if (_game.TryHold())
                {
                    _audio.PlaySfx(SfxKind.Hold);
                    RefreshHud();
                }

                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_paused || _resultShown || _settingsPanel.Visible)
        {
            return;
        }

        if (_game.IsGameOver)
        {
            if (!_resultShown)
            {
                RefreshHud();
                ShowResult();
            }

            return;
        }

        _input.Tick(delta);

        _game.Tick(delta, _input.DasArr.IsSoftDropHeld, _settings.SoftDropFactor);

        // Update tempo for R15 danger state or high Marathon level
        var fastTempo = _game.GetEffectiveDangerRow() >= TetrisGame.DangerLevel1Row
            || _game.IsNextSpawnBlocked()
            || (_game.Mode == GameMode.Marathon && _game.Level >= 10);
        _audio.SetDangerTempo(fastTempo);
        ArcadeTheme.UpdateBackgroundShader(_bgRect, GetNormalizedDangerLevel());

        RefreshHud();
    }

    private float GetNormalizedDangerLevel() => _boardRenderer.CurrentDangerLevel switch
    {
        2 => 1.0f,
        1 => 0.55f,
        _ => 0f,
    };

    internal TetrisGame CurrentGame => _game;

    internal void HideVirtualPadForE2E()
    {
        _virtualPad.Visible = false;
        _virtualPad.ResetTouches();
        _inputModeLabel.Text = "键盘";
        _inputModeLabel.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
    }

    internal void StartCustomTestGame(GameMode mode, IPieceGenerator generator, Action<Board> setupBoard)
    {
        _paused = false;
        _resultShown = false;
        _pauseOverlay.Visible = false;
        _resultOverlay.Visible = false;
        _input.ResetAll();

        _game = new TetrisGame(mode, 1u, customGenerator: generator);
        setupBoard(_game.Board);
        _game.PieceLocked += OnPieceLocked;
        _game.GameEnded += OnGameEnded;

        _boardRenderer.BindGame(_game);
        _garbageGauge.UpdateFromQueue(_game.Garbage);
        _modeTitle.Text = "E2E T-SPIN 按键验证";

        _audio.StopBgm();
        SyncInputEnabled();
        RefreshHud();
    }

    private void StartNewGame(GameMode mode)
    {
        _paused = false;
        _resultShown = false;
        _pauseOverlay.Visible = false;
        _resultOverlay.Visible = false;
        _input.ResetAll();

        _game = new TetrisGame(mode, SeedHelper.CreateSeed());
        _game.PieceLocked += OnPieceLocked;
        _game.GameEnded += OnGameEnded;

        _boardRenderer.BindGame(_game);
        _garbageGauge.UpdateFromQueue(_game.Garbage);
        _modeTitle.Text = mode == GameMode.Sprint40L ? "40 行竞速 (40L SPRINT)" : "无尽马拉松 (MARATHON)";
        _statsCard.SetExpanded(false);
        if (mode == GameMode.Sprint40L)
        {
            _statsCard.SetPrimarySub("LINES", "0 / 40");
        }
        else
        {
            _statsCard.SetPrimarySub(null, null);
        }

        _audio.StartBgm(fastTempo: false);
        SyncInputEnabled();
        RefreshHud();
    }

    private void ExecuteHardDrop()
    {
        var before = _game.Active;
        var ghostY = _game.GetGhostY();
        _boardRenderer.NotifyHardDrop(before, ghostY);
        _game.HardDrop();
        _audio.PlaySfx(SfxKind.HardDrop);
        RefreshHud();
    }

    private void OnPieceLocked(ClearResult result)
    {
        _boardRenderer.NotifyClear(result);

        if (result.CancelledGarbage > 0)
        {
            _garbageGauge.TriggerCounterFlash(result.CancelledGarbage);
        }

        if (result.RisenGarbage > 0)
        {
            _audio.PlaySfx(SfxKind.GarbageRise);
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

        if (result.IsBackToBack)
        {
            _audio.PlaySfx(SfxKind.BackToBack);
        }

        if (result.Combo >= 1)
        {
            _audio.PlayCombo(result.Combo);
        }
    }

    private void OnGameEnded(GameEndReason reason)
    {
        _ = reason;
        if (!_resultShown)
        {
            RefreshHud();
            ShowResult();
        }
    }

    private void ShowResult()
    {
        _resultShown = true;
        _audio.StopBgm();

        var isWin = _game.EndReason == GameEndReason.SprintCompleted;
        _audio.PlaySfx(isWin ? SfxKind.SprintWin : SfxKind.GameOver);

        var elapsedMs = (int)Math.Round(_game.ElapsedSeconds * 1000.0);
        var pps = _game.ElapsedSeconds > 0.05 ? _game.PiecesPlaced / _game.ElapsedSeconds : 0.0;
        var isNewRecord = false;

        if (_game.Mode == GameMode.Sprint40L)
        {
            if (isWin && (_records.SprintBestTimeMs == 0 || elapsedMs < _records.SprintBestTimeMs))
            {
                _records.SprintBestTimeMs = elapsedMs;
                _records.SprintBestPps = pps;
                isNewRecord = true;
                RecordsStore.Save(_records);
            }

            _resultTitle.Text = isWin ? (isNewRecord ? "40L 完成！新纪录！" : "40L 竞速完成！") : "挑战结束";
            _resultTitle.AddThemeColorOverride("font_color", isWin ? ThemePalette.AccentGold : ThemePalette.DangerRed);
            _resultBody.Text =
                $"用时: {MainMenuController.FormatTimeMs(elapsedMs)}\n" +
                $"消除行数: {_game.LinesCleared} / 40\n" +
                $"落块数: {_game.PiecesPlaced}  (PPS: {pps:F2})\n" +
                $"T-Spin: {_game.TSpinCount}  ·  得分: {_game.Score:N0}";
        }
        else
        {
            if (_game.Score > _records.MarathonBestScore)
            {
                _records.MarathonBestScore = _game.Score;
                isNewRecord = true;
            }

            if (_game.LinesCleared > _records.MarathonBestLines)
            {
                _records.MarathonBestLines = _game.LinesCleared;
            }

            if (_game.Level > _records.MarathonBestLevel)
            {
                _records.MarathonBestLevel = _game.Level;
            }

            if (pps > _records.MarathonBestPps)
            {
                _records.MarathonBestPps = pps;
            }

            _records.MarathonTotalTSpins += _game.TSpinCount;
            RecordsStore.Save(_records);

            _resultTitle.Text = isNewRecord ? "新纪录！" : "GAME OVER";
            _resultTitle.AddThemeColorOverride("font_color", isNewRecord ? ThemePalette.AccentGold : ThemePalette.DangerRed);
            _resultBody.Text =
                $"得分: {_game.Score:N0}\n" +
                $"消除行数: {_game.LinesCleared}  ·  等级: Lv.{_game.Level}\n" +
                $"用时: {MainMenuController.FormatTimeMs(elapsedMs)}  ·  PPS: {pps:F2}\n" +
                $"T-Spin: {_game.TSpinCount}  (Mini: {_game.TSpinMiniCount})  ·  PC: {_game.PerfectClearCount}";
        }

        _resultOverlay.Visible = true;
        var badgeTex = ArcadeTheme.GetResultBadge(isWin ? "clear" : "ko");
        _resultBadgeRect.Texture = badgeTex;
        _resultBadgeRect.Visible = badgeTex is not null;
        ArcadeTheme.AnimateModalPopIn(_resultPanel);
        SyncInputEnabled();
        RefreshHud();
    }

    private void TogglePause()
    {
        _paused = !_paused;
        _pauseOverlay.Visible = _paused;
        if (_paused)
        {
            ArcadeTheme.AnimateModalPopIn(_pausePanel);
        }

        _audio.SetPaused(_paused);
        SyncInputEnabled();
    }

    private void SyncInputEnabled()
    {
        var enabled = !_paused && !_resultShown && !_settingsPanel.Visible;
        _input.GameplayInputEnabled = enabled;
        _virtualPad.InputEnabled = enabled;
    }

    private void ApplyInputLayout()
    {
        var showPad = _gamepadDetector.ShouldShowVirtualPad(_settings);
        _virtualPad.ApplySettings(_settings);
        _virtualPad.Visible = showPad;
        if (!showPad)
        {
            _virtualPad.ResetTouches();
        }

        _topLeft.OffsetLeft = 24f + _settings.TopLeftOffsetX;
        _topLeft.OffsetRight = 258f + _settings.TopLeftOffsetX;
        _topLeft.OffsetTop = 8f + _settings.TopLeftOffsetY;

        if (_gamepadDetector.HasGamepad)
        {
            _inputModeLabel.Text = "🎮 手柄";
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

        // Main board stays full-height in both touch and gamepad/PC modes; only slight horizontal breathing room changes.
        _playRow.AddThemeConstantOverride("separation", showPad ? 12 : 14);
        _boardRenderer.CustomMinimumSize = new Vector2(showPad ? 344f : 356f, 648f);
        _garbageGauge.CustomMinimumSize = new Vector2(36f, 624f);
        _nextPreview.CustomMinimumSize = new Vector2(136f, 380f);
    }

    private void RefreshHud()
    {
        _holdPreview.SetSinglePiece(_game.HoldPiece, _game.HoldUsedThisTurn);

        Span<PieceType> nextBuf = stackalloc PieceType[TetrisGame.NextPreviewCount];
        _game.CopyNext(nextBuf);
        _nextPreview.SetPieces(nextBuf);

        _garbageGauge.UpdateFromQueue(_game.Garbage);

        var elapsedMs = (int)Math.Round(_game.ElapsedSeconds * 1000.0);
        _timerLabel.Text = MainMenuController.FormatTimeMs(elapsedMs);
        _statsCard.SetScore(_game.Score);
        if (_game.Mode == GameMode.Sprint40L)
        {
            _statsCard.SetPrimarySub("LINES", $"{_game.LinesCleared} / 40");
        }

        _levelVal.Text = $"Lv.{_game.Level}";
        _linesVal.Text = _game.Mode == GameMode.Sprint40L
            ? $"{_game.LinesCleared} / 40"
            : _game.LinesCleared.ToString();

        var pps = _game.ElapsedSeconds > 0.05 ? _game.PiecesPlaced / _game.ElapsedSeconds : 0.0;
        _ppsVal.Text = $"{pps:F2}";
        _tspinVal.Text = $"{_game.TSpinCount}";
        _comboVal.Text = _game.Combo >= 1
            ? $"×{_game.Combo}" + (_game.IsBackToBackActive ? "  B2B" : "")
            : (_game.IsBackToBackActive ? "B2B" : "--");

        _bestVal.Text = _game.Mode == GameMode.Sprint40L
            ? (_records.SprintBestTimeMs > 0 ? MainMenuController.FormatTimeMs(_records.SprintBestTimeMs) : "--:--.--")
            : _records.MarathonBestScore.ToString("N0");
    }

    private void BuildUi()
    {
        _bgRect = ArcadeTheme.CreateArcadeBackground(isGameplay: true);
        AddChild(_bgRect);

        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        // Top Bar wrapped in subtle translucent indigo glass header strip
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

        var backBtn = ThemePalette.MakeStyledButton("返回", ThemePalette.TextMuted, 18);
        backBtn.CustomMinimumSize = new Vector2(92f, 42f);
        backBtn.Pressed += () =>
        {
            _audio.StopBgm();
            GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
        };
        topBar.AddChild(backBtn);

        _modeTitle = new Label
        {
            Text = "MARATHON",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_modeTitle, 25, Colors.White, outlineSize: 4);
        topBar.AddChild(_modeTitle);

        _inputModeLabel = new Label
        {
            Text = "键盘",
            CustomMinimumSize = new Vector2(82f, 0f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_inputModeLabel, 17, ThemePalette.TextMuted, outlineSize: 3);
        topBar.AddChild(_inputModeLabel);

        _timerLabel = new Label
        {
            Text = "00:00.00",
            CustomMinimumSize = new Vector2(130f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_timerLabel, 24, ThemePalette.CounterCyan, outlineSize: 4);
        topBar.AddChild(_timerLabel);

        var pauseBtn = ThemePalette.MakeStyledButton("暂停", ThemePalette.BorderAccent, 18);
        pauseBtn.CustomMinimumSize = new Vector2(88f, 42f);
        pauseBtn.Pressed += () => { if (!_resultShown) TogglePause(); };
        topBar.AddChild(pauseBtn);

        var restartBtn = ThemePalette.MakeStyledButton("重开", ThemePalette.WarnOrange, 18);
        restartBtn.CustomMinimumSize = new Vector2(88f, 42f);
        restartBtn.Pressed += () => StartNewGame(_game.Mode);
        topBar.AddChild(restartBtn);

        var settingsBtn = ThemePalette.MakeStyledButton("设置", ThemePalette.BorderAccent, 18);
        settingsBtn.CustomMinimumSize = new Vector2(88f, 42f);
        settingsBtn.Pressed += () =>
        {
            if (!_paused && !_resultShown)
            {
                TogglePause();
            }

            _pauseOverlay.Visible = false;
            _settingsPanel.Open(_settings);
            SyncInputEnabled();
        };
        topBar.AddChild(settingsBtn);

        // Main Play Area: full-height centered [Gauge + Board + Next4] inside virtual pad safe zone,
        // with HOLD + default-collapsed score card anchored top-left above the left D-pad.
        var playArea = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(playArea);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        center.MouseFilter = MouseFilterEnum.Ignore;
        playArea.AddChild(center);

        _playRow = new HBoxContainer();
        _playRow.AddThemeConstantOverride("separation", 12);
        center.AddChild(_playRow);

        // Left of board (beside garbage gauge): HOLD preview, symmetrical with NEXT 1-4 on the right
        _holdPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(126f, 114f),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _holdPreview.Configure("HOLD", 22f);
        _playRow.AddChild(_holdPreview);

        // Garbage Gauge (R12)
        _garbageGauge = new GarbageGauge { CustomMinimumSize = new Vector2(36f, 624f) };
        _playRow.AddChild(_garbageGauge);

        // Center: BoardRenderer (10x20 + 2-row spawn dashed Next[0]), stays full height
        _boardRenderer = new BoardRenderer { CustomMinimumSize = new Vector2(344f, 648f) };
        _playRow.AddChild(_boardRenderer);

        // Right of board: Next 4 queue (R8)
        _nextPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(136f, 380f),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _nextPreview.Configure("NEXT 1-4", 20f);
        _playRow.AddChild(_nextPreview);

        // Top-Left corner (above left D-pad): Collapsible Score Card (default collapsed)
        _topLeft = new VBoxContainer
        {
            OffsetLeft = 24f,
            OffsetTop = 8f,
            OffsetRight = 258f,
        };
        _topLeft.AddThemeConstantOverride("separation", 10);
        playArea.AddChild(_topLeft);

        _statsCard = new CollapsibleStatsCard { Name = "CollapsibleStatsCard" };
        _levelVal = _statsCard.AddDetailItem("LEVEL", "Lv.1", ThemePalette.CounterCyan);
        _linesVal = _statsCard.AddDetailItem("LINES", "0", ThemePalette.TextPrimary);
        _ppsVal = _statsCard.AddDetailItem("PPS", "0.00", ThemePalette.TextPrimary);
        _tspinVal = _statsCard.AddDetailItem("T-SPIN", "0", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.25f));
        _comboVal = _statsCard.AddDetailItem("COMBO", "--", ThemePalette.WarnYellow);
        _bestVal = _statsCard.AddDetailItem("BEST", "0", ThemePalette.AccentGold);
        _topLeft.AddChild(_statsCard);

        // Multi-touch Virtual Pad (R6) — placed above play area and below modal overlays
        _virtualPad = new VirtualPad { Name = "VirtualPad", Visible = false };
        AddChild(_virtualPad);

        // Pause Overlay
        _pauseOverlay = BuildModalOverlay(out var pv, out _pausePanel, "已暂停", ThemePalette.CounterCyan);
        var resumeBtn = ThemePalette.MakeStyledButton("继续游戏", ThemePalette.BorderAccent, 23);
        resumeBtn.CustomMinimumSize = new Vector2(280f, 58f);
        resumeBtn.Pressed += TogglePause;
        pv.AddChild(resumeBtn);

        var pauseSettingsBtn = ThemePalette.MakeStyledButton("设置", ThemePalette.TextMuted, 22);
        pauseSettingsBtn.CustomMinimumSize = new Vector2(280f, 54f);
        pauseSettingsBtn.Pressed += () =>
        {
            _pauseOverlay.Visible = false;
            _settingsPanel.Open(_settings);
            SyncInputEnabled();
        };
        pv.AddChild(pauseSettingsBtn);

        var pauseMenuBtn = ThemePalette.MakeStyledButton("返回主菜单", ThemePalette.WarnOrange, 22);
        pauseMenuBtn.CustomMinimumSize = new Vector2(280f, 54f);
        pauseMenuBtn.Pressed += () =>
        {
            _audio.StopBgm();
            GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
        };
        pv.AddChild(pauseMenuBtn);

        // Result Overlay
        _resultOverlay = BuildModalOverlay(out var resBox, out _resultPanel, "GAME OVER", ThemePalette.DangerRed, out _resultTitle);
        _resultBadgeRect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0f, 108f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        resBox.AddChild(_resultBadgeRect);
        resBox.MoveChild(_resultBadgeRect, 0);

        _resultBody = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_resultBody, 22, ThemePalette.TextPrimary, outlineSize: 3);
        resBox.AddChild(_resultBody);

        var retryBtn = ThemePalette.MakeStyledButton("再来一局 (R)", ThemePalette.GetPieceColor(PieceType.I), 23);
        retryBtn.CustomMinimumSize = new Vector2(280f, 58f);
        retryBtn.Pressed += () => StartNewGame(_game.Mode);
        resBox.AddChild(retryBtn);

        var resMenuBtn = ThemePalette.MakeStyledButton("返回主菜单", ThemePalette.TextMuted, 22);
        resMenuBtn.CustomMinimumSize = new Vector2(280f, 54f);
        resMenuBtn.Pressed += () =>
        {
            _audio.StopBgm();
            GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
        };
        resBox.AddChild(resMenuBtn);
    }

    private Control BuildModalOverlay(out VBoxContainer contentBox, out PanelContainer panelContainer, string title, Color titleColor)
        => BuildModalOverlay(out contentBox, out panelContainer, title, titleColor, out _);

    private Control BuildModalOverlay(out VBoxContainer contentBox, out PanelContainer panelContainer, string title, Color titleColor, out Label titleLabel)
    {
        var overlay = new Control { Visible = false };
        overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(overlay);

        var dim = new ColorRect { Color = new Color(0.03f, 0.04f, 0.14f, 0.72f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(dim);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(center);

        panelContainer = new PanelContainer { CustomMinimumSize = new Vector2(620f, 440f) };
        panelContainer.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 16, contentPadY: 16));
        center.AddChild(panelContainer);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_right", 28);
        margin.AddThemeConstantOverride("margin_top", 22);
        margin.AddThemeConstantOverride("margin_bottom", 22);
        panelContainer.AddChild(margin);

        contentBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        contentBox.AddThemeConstantOverride("separation", 16);
        margin.AddChild(contentBox);

        titleLabel = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(titleLabel, 34, titleColor, outlineSize: 5);
        contentBox.AddChild(titleLabel);

        return overlay;
    }
}
