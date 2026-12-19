using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Godot.Audio;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

public sealed partial class SinglePlayerController : Control
{
    private SettingsData _settings = null!;
    private RecordsData _records = null!;
    private AudioController _audio = null!;
    private SettingsPanel _settingsPanel = null!;

    private TetrisGame _game = null!;
    private BoardRenderer _boardRenderer = null!;
    private PiecePreviewControl _holdPreview = null!;
    private PiecePreviewControl _nextPreview = null!;
    private GarbageGauge _garbageGauge = null!;

    private Label _modeTitle = null!;
    private Label _timerLabel = null!;
    private Label _scoreVal = null!;
    private Label _levelVal = null!;
    private Label _linesVal = null!;
    private Label _ppsVal = null!;
    private Label _tspinVal = null!;
    private Label _comboVal = null!;
    private Label _bestVal = null!;

    private Control _pauseOverlay = null!;
    private Control _resultOverlay = null!;
    private Label _resultTitle = null!;
    private Label _resultBody = null!;

    private bool _paused;
    private bool _resultShown;

    // Basic keyboard DAS/ARR state (M4 will unify with gamepad & virtual touch pad)
    private int _heldDir;
    private double _dasTimer;
    private double _arrTimer;
    private bool _dasCharged;
    private bool _leftHeld;
    private bool _rightHeld;
    private bool _downHeld;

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
        _settingsPanel.Closed += () =>
        {
            if (!_resultShown && _paused)
            {
                _pauseOverlay.Visible = true;
            }
        };
        AddChild(_settingsPanel);

        StartNewGame(GameSessionArgs.PendingMode);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || key.Echo)
        {
            return;
        }

        if (key.Pressed && key.Keycode == Key.Escape)
        {
            if (_settingsPanel.Visible)
            {
                _settingsPanel.Visible = false;
                return;
            }

            if (!_resultShown)
            {
                TogglePause();
            }

            return;
        }

        if (key.Pressed && key.Keycode == Key.R && !_settingsPanel.Visible)
        {
            StartNewGame(_game.Mode);
            return;
        }

        if (_paused || _resultShown || _settingsPanel.Visible)
        {
            return;
        }

        if (key.Keycode == Key.Left)
        {
            _leftHeld = key.Pressed;
            if (key.Pressed)
            {
                SetHorizontalDirection(-1);
            }
            else if (_heldDir == -1)
            {
                SetHorizontalDirection(_rightHeld ? 1 : 0);
            }
        }
        else if (key.Keycode == Key.Right)
        {
            _rightHeld = key.Pressed;
            if (key.Pressed)
            {
                SetHorizontalDirection(1);
            }
            else if (_heldDir == 1)
            {
                SetHorizontalDirection(_leftHeld ? -1 : 0);
            }
        }
        else if (key.Keycode == Key.Down)
        {
            _downHeld = key.Pressed;
            if (key.Pressed && _game.TrySoftDropStep())
            {
                _audio.PlaySfx(SfxKind.SoftDrop);
            }
        }
        else if (key.Pressed)
        {
            switch (key.Keycode)
            {
                case Key.Space:
                case Key.Up:
                    ExecuteHardDrop();
                    break;
                case Key.Z:
                    if (_game.TryRotateCcw()) _audio.PlaySfx(SfxKind.Rotate);
                    break;
                case Key.X:
                    if (_game.TryRotateCw()) _audio.PlaySfx(SfxKind.Rotate);
                    break;
                case Key.A:
                    if (_game.TryRotate180()) _audio.PlaySfx(SfxKind.Rotate);
                    break;
                case Key.C:
                case Key.Shift:
                    if (_game.TryHold()) _audio.PlaySfx(SfxKind.Hold);
                    break;
                case Key.F9:
                    // Debug key to test R12 gauge, R13 rise, and R15 danger red glow
                    var hole = (int)(SeedHelper.CreateSeed() % 10u);
                    _game.ReceiveGarbage(4, hole);
                    _garbageGauge.TriggerIncomingFlash();
                    _audio.PlaySfx(SfxKind.GarbageWarn);
                    break;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_paused || _resultShown || _settingsPanel.Visible || _game.IsGameOver)
        {
            return;
        }

        UpdateHorizontalDasArr(delta);

        var prevLines = _game.LinesCleared;
        _game.Tick(delta, _downHeld, _settings.SoftDropFactor);

        // Update tempo for R15 danger state or high Marathon level
        var fastTempo = _game.GetEffectiveDangerRow() >= TetrisGame.DangerLevel1Row
            || _game.IsNextSpawnBlocked()
            || (_game.Mode == GameMode.Marathon && _game.Level >= 10);
        _audio.SetDangerTempo(fastTempo);

        if (_game.LinesCleared != prevLines || true)
        {
            RefreshHud();
        }
    }

    private void StartNewGame(GameMode mode)
    {
        _paused = false;
        _resultShown = false;
        _pauseOverlay.Visible = false;
        _resultOverlay.Visible = false;
        _heldDir = 0;
        _leftHeld = false;
        _rightHeld = false;
        _downHeld = false;
        _dasTimer = 0;
        _arrTimer = 0;
        _dasCharged = false;

        _game = new TetrisGame(mode, SeedHelper.CreateSeed());
        _game.PieceLocked += OnPieceLocked;

        _boardRenderer.BindGame(_game);
        _garbageGauge.UpdateFromQueue(_game.Garbage);
        _modeTitle.Text = mode == GameMode.Sprint40L ? "40 行竞速 (40L SPRINT)" : "无尽马拉松 (MARATHON)";

        _audio.StartBgm(fastTempo: false);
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

        if (_game.IsGameOver && !_resultShown)
        {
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
                $"用时：{MainMenuController.FormatTimeMs(elapsedMs)}\n" +
                $"消除行数：{_game.LinesCleared} / 40\n" +
                $"落块数：{_game.PiecesPlaced}  (PPS: {pps:F2})\n" +
                $"T-Spin：{_game.TSpinCount}  ·  得分：{_game.Score:N0}";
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
                $"得分：{_game.Score:N0}\n" +
                $"消除行数：{_game.LinesCleared}  ·  等级：Lv.{_game.Level}\n" +
                $"用时：{MainMenuController.FormatTimeMs(elapsedMs)}  ·  PPS: {pps:F2}\n" +
                $"T-Spin：{_game.TSpinCount}  (Mini: {_game.TSpinMiniCount})  ·  PC: {_game.PerfectClearCount}";
        }

        _resultOverlay.Visible = true;
        RefreshHud();
    }

    private void TogglePause()
    {
        _paused = !_paused;
        _pauseOverlay.Visible = _paused;
        _audio.SetPaused(_paused);
    }

    private void SetHorizontalDirection(int dir)
    {
        _heldDir = dir;
        _dasTimer = 0;
        _arrTimer = 0;
        _dasCharged = false;

        if (dir != 0 && _game.TryMoveHorizontal(dir))
        {
            _audio.PlaySfx(SfxKind.Move);
        }
    }

    private void UpdateHorizontalDasArr(double delta)
    {
        if (_heldDir == 0)
        {
            return;
        }

        var dasSec = _settings.DasMs / 1000.0;
        var arrSec = _settings.ArrMs / 1000.0;

        if (!_dasCharged)
        {
            _dasTimer += delta;
            if (_dasTimer >= dasSec)
            {
                _dasCharged = true;
                _arrTimer = _dasTimer - dasSec;
                TriggerArrStep(arrSec);
            }
        }
        else
        {
            _arrTimer += delta;
            TriggerArrStep(arrSec);
        }
    }

    private void TriggerArrStep(double arrSec)
    {
        if (arrSec <= 0.0001)
        {
            var moved = false;
            while (_game.TryMoveHorizontal(_heldDir))
            {
                moved = true;
            }

            if (moved) _audio.PlaySfx(SfxKind.Move);
            _arrTimer = 0;
            return;
        }

        while (_arrTimer >= arrSec)
        {
            _arrTimer -= arrSec;
            if (_game.TryMoveHorizontal(_heldDir))
            {
                _audio.PlaySfx(SfxKind.Move);
            }
            else
            {
                break;
            }
        }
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
        _scoreVal.Text = _game.Score.ToString("N0");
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
        var bg = new ColorRect { Color = ThemePalette.Background };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        // Top Bar
        var topMargin = new MarginContainer();
        topMargin.AddThemeConstantOverride("margin_left", 24);
        topMargin.AddThemeConstantOverride("margin_right", 24);
        topMargin.AddThemeConstantOverride("margin_top", 10);
        topMargin.AddThemeConstantOverride("margin_bottom", 4);
        root.AddChild(topMargin);

        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 12);
        topMargin.AddChild(topBar);

        var backBtn = ThemePalette.MakeStyledButton("返回", ThemePalette.TextMuted, 15);
        backBtn.CustomMinimumSize = new Vector2(84f, 36f);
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
        _modeTitle.AddThemeFontSizeOverride("font_size", 20);
        _modeTitle.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        topBar.AddChild(_modeTitle);

        _timerLabel = new Label
        {
            Text = "00:00.00",
            CustomMinimumSize = new Vector2(110f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _timerLabel.AddThemeFontSizeOverride("font_size", 20);
        _timerLabel.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        topBar.AddChild(_timerLabel);

        var pauseBtn = ThemePalette.MakeStyledButton("暂停", ThemePalette.BorderAccent, 15);
        pauseBtn.CustomMinimumSize = new Vector2(78f, 36f);
        pauseBtn.Pressed += () => { if (!_resultShown) TogglePause(); };
        topBar.AddChild(pauseBtn);

        var restartBtn = ThemePalette.MakeStyledButton("重开", ThemePalette.WarnOrange, 15);
        restartBtn.CustomMinimumSize = new Vector2(78f, 36f);
        restartBtn.Pressed += () => StartNewGame(_game.Mode);
        topBar.AddChild(restartBtn);

        var settingsBtn = ThemePalette.MakeStyledButton("设置", ThemePalette.BorderAccent, 15);
        settingsBtn.CustomMinimumSize = new Vector2(78f, 36f);
        settingsBtn.Pressed += () =>
        {
            if (!_paused && !_resultShown)
            {
                TogglePause();
            }

            _pauseOverlay.Visible = false;
            _settingsPanel.Open(_settings);
        };
        topBar.AddChild(settingsBtn);

        // Main Play Area
        var center = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(center);

        var playRow = new HBoxContainer();
        playRow.AddThemeConstantOverride("separation", 14);
        center.AddChild(playRow);

        // Left: Hold Box
        var leftCol = new VBoxContainer();
        leftCol.AddThemeConstantOverride("separation", 12);
        playRow.AddChild(leftCol);

        _holdPreview = new PiecePreviewControl { CustomMinimumSize = new Vector2(130f, 120f) };
        _holdPreview.Configure("HOLD", 22f);
        leftCol.AddChild(_holdPreview);

        // Garbage Gauge (R12)
        _garbageGauge = new GarbageGauge { CustomMinimumSize = new Vector2(36f, 608f) };
        playRow.AddChild(_garbageGauge);

        // Center: BoardRenderer (10x20 + 2-row spawn dashed Next[0])
        _boardRenderer = new BoardRenderer { CustomMinimumSize = new Vector2(336f, 628f) };
        playRow.AddChild(_boardRenderer);

        // Right: Next 4 queue (R8) + Stats Card
        _nextPreview = new PiecePreviewControl { CustomMinimumSize = new Vector2(136f, 380f) };
        _nextPreview.Configure("NEXT 1-4", 20f);
        var rightCol = new VBoxContainer();
        rightCol.AddThemeConstantOverride("separation", 14);
        rightCol.AddChild(_nextPreview);

        var statsPanel = new PanelContainer { CustomMinimumSize = new Vector2(190f, 0f) };
        statsPanel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, ThemePalette.Border, 1, 8));
        var statsMargin = new MarginContainer();
        statsMargin.AddThemeConstantOverride("margin_left", 16);
        statsMargin.AddThemeConstantOverride("margin_right", 16);
        statsMargin.AddThemeConstantOverride("margin_top", 12);
        statsMargin.AddThemeConstantOverride("margin_bottom", 12);
        statsPanel.AddChild(statsMargin);

        var sv = new VBoxContainer();
        sv.AddThemeConstantOverride("separation", 8);
        statsMargin.AddChild(sv);

        _scoreVal = AddStatRow(sv, "SCORE", "0", ThemePalette.TextPrimary);
        _levelVal = AddStatRow(sv, "LEVEL", "Lv.1", ThemePalette.CounterCyan);
        _linesVal = AddStatRow(sv, "LINES", "0", ThemePalette.TextPrimary);
        _ppsVal = AddStatRow(sv, "PPS", "0.00", ThemePalette.TextPrimary);
        _tspinVal = AddStatRow(sv, "T-SPIN", "0", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.25f));
        _comboVal = AddStatRow(sv, "COMBO", "--", ThemePalette.WarnYellow);
        _bestVal = AddStatRow(sv, "BEST", "0", ThemePalette.AccentGold);

        playRow.AddChild(rightCol);
        playRow.AddChild(statsPanel);

        // Pause Overlay
        _pauseOverlay = BuildModalOverlay(out var pv, "已暂停", ThemePalette.CounterCyan);
        var resumeBtn = ThemePalette.MakeStyledButton("继续游戏", ThemePalette.BorderAccent, 20);
        resumeBtn.CustomMinimumSize = new Vector2(220f, 48f);
        resumeBtn.Pressed += TogglePause;
        pv.AddChild(resumeBtn);

        var pauseSettingsBtn = ThemePalette.MakeStyledButton("设置", ThemePalette.TextMuted, 18);
        pauseSettingsBtn.CustomMinimumSize = new Vector2(220f, 44f);
        pauseSettingsBtn.Pressed += () =>
        {
            _pauseOverlay.Visible = false;
            _settingsPanel.Open(_settings);
        };
        pv.AddChild(pauseSettingsBtn);

        var pauseMenuBtn = ThemePalette.MakeStyledButton("返回主菜单", ThemePalette.WarnOrange, 18);
        pauseMenuBtn.CustomMinimumSize = new Vector2(220f, 44f);
        pauseMenuBtn.Pressed += () =>
        {
            _audio.StopBgm();
            GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
        };
        pv.AddChild(pauseMenuBtn);

        // Result Overlay
        _resultOverlay = BuildModalOverlay(out var resBox, "GAME OVER", ThemePalette.DangerRed, out _resultTitle);
        _resultBody = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _resultBody.AddThemeFontSizeOverride("font_size", 18);
        _resultBody.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        resBox.AddChild(_resultBody);

        var retryBtn = ThemePalette.MakeStyledButton("再来一局 (R)", ThemePalette.GetPieceColor(PieceType.I), 20);
        retryBtn.CustomMinimumSize = new Vector2(220f, 48f);
        retryBtn.Pressed += () => StartNewGame(_game.Mode);
        resBox.AddChild(retryBtn);

        var resMenuBtn = ThemePalette.MakeStyledButton("返回主菜单", ThemePalette.TextMuted, 18);
        resMenuBtn.CustomMinimumSize = new Vector2(220f, 44f);
        resMenuBtn.Pressed += () =>
        {
            _audio.StopBgm();
            GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
        };
        resBox.AddChild(resMenuBtn);
    }

    private static Label AddStatRow(VBoxContainer parent, string key, string value, Color valueColor)
    {
        var k = new Label { Text = key };
        k.AddThemeFontSizeOverride("font_size", 12);
        k.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        parent.AddChild(k);

        var v = new Label { Text = value };
        v.AddThemeFontSizeOverride("font_size", 22);
        v.AddThemeColorOverride("font_color", valueColor);
        parent.AddChild(v);
        return v;
    }

    private Control BuildModalOverlay(out VBoxContainer contentBox, string title, Color titleColor)
        => BuildModalOverlay(out contentBox, title, titleColor, out _);

    private Control BuildModalOverlay(out VBoxContainer contentBox, string title, Color titleColor, out Label titleLabel)
    {
        var overlay = new Control { Visible = false };
        overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(overlay);

        var dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.72f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(dim);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(400f, 280f) };
        panel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, titleColor, 2, 12));
        center.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_right", 28);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        panel.AddChild(margin);

        contentBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        contentBox.AddThemeConstantOverride("separation", 14);
        margin.AddChild(contentBox);

        titleLabel = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 28);
        titleLabel.AddThemeColorOverride("font_color", titleColor);
        contentBox.AddChild(titleLabel);

        return overlay;
    }
}
