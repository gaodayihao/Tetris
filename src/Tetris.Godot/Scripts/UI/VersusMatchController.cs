using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Protocol;
using Tetris.Godot.Audio;
using Tetris.Godot.GameInput;
using Tetris.Godot.Network;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

/// <summary>
/// 1v1 LAN versus match controller implementing docs/DESIGN.md §6.1 approved layout:
/// - Full-height centered [GarbageGauge + BoardRenderer + Next 1-4] inside safe zone
/// - Top-left HOLD + default-collapsed CollapsibleStatsCard (above left D-pad)
/// - Top-right OpponentBoardRenderer (compact above right 4 icons; enlarged when gamepad/PC hides pad)
/// - R14 AttackFxOverlay, R15 danger glow, R16 multi-round series inter-round & final summaries.
/// </summary>
public sealed partial class VersusMatchController : Control
{
    private const double SnapshotIntervalSec = 0.06;

    private SettingsData _settings = null!;
    private AudioController _audio = null!;
    private SettingsPanel _settingsPanel = null!;
    private GamepadDetector _gamepadDetector = null!;
    private UnifiedInputController _input = null!;
    private VirtualPad _virtualPad = null!;
    private ENetMatchSession _session = null!;

    private TetrisGame? _game;
    private readonly byte[] _nibbleScratch = new byte[Board.GridNibblesLength];
    private uint _snapshotSeq;
    private double _snapshotTimer;
    private double _countdownRemaining;
    private bool _inCountdown;
    private bool _localTopOutSent;
    private bool _resultVisible;

    private HBoxContainer _playRow = null!;
    private VBoxContainer _topLeft = null!;
    private BoardRenderer _boardRenderer = null!;
    private PiecePreviewControl _holdPreview = null!;
    private PiecePreviewControl _nextPreview = null!;
    private GarbageGauge _garbageGauge = null!;
    private CollapsibleStatsCard _statsCard = null!;
    private OpponentBoardRenderer _opponentBoard = null!;
    private AttackFxOverlay _fxOverlay = null!;

    private Label _matchTitleLabel = null!;
    private Label _timerLabel = null!;
    private Label _inputModeLabel = null!;
    private Label _pingLabel = null!;
    private Label _linesVal = null!;
    private Label _ppsVal = null!;
    private Label _tspinVal = null!;
    private Label _comboVal = null!;

    private Control _countdownOverlay = null!;
    private Label _countdownLabel = null!;

    private Control _resultOverlay = null!;
    private Label _resultTitle = null!;
    private Label _resultSubtitle = null!;
    private Label _resultP0Stats = null!;
    private Label _resultP1Stats = null!;
    private Label _resultWaitLabel = null!;
    private Button _continueBtn = null!;
    private Button _returnLobbyBtn = null!;
    private TextureRect _bgRect = null!;
    private PanelContainer _resultPanel = null!;
    private TextureRect _resultBadgeRect = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _settings = SettingsStore.Load();
        ArcadeTheme.ApplySettings(_settings);

        var existing = GameSessionArgs.ActiveLanSession;
        if (existing is null || !GodotObject.IsInstanceValid(existing) || existing.Phase == SessionPhase.Disconnected)
        {
            GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
            return;
        }

        _session = existing;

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
        _input.DasArr.TryMoveHorizontal = dir => _game is not null && _game.TryMoveHorizontal(dir);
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
            _opponentBoard.QueueRedraw();
            ApplyInputLayout();
        };
        _settingsPanel.Closed += SyncInputEnabled;
        AddChild(_settingsPanel);

        _session.MatchStarted += OnMatchStarted;
        _session.OpponentSnapshotReceived += OnOpponentSnapshot;
        _session.GarbageAttackReceived += OnGarbageAttackReceived;
        _session.MatchResultReceived += OnMatchResultReceived;
        _session.ContinueStateChanged += RefreshResultWaitState;
        _session.LobbyStateChanged += OnLobbyStateChanged;
        _session.Disconnected += OnDisconnected;

        _opponentBoard.SetOpponentName(_session.RemotePlayerName);
        ApplyInputLayout();

        // Start the round that triggered entry into VersusMatch
        if (_session.LatestMatchStart.MatchId != 0)
        {
            BeginRound(_session.LatestMatchStart);
        }
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_session))
        {
            _session.MatchStarted -= OnMatchStarted;
            _session.OpponentSnapshotReceived -= OnOpponentSnapshot;
            _session.GarbageAttackReceived -= OnGarbageAttackReceived;
            _session.MatchResultReceived -= OnMatchResultReceived;
            _session.ContinueStateChanged -= RefreshResultWaitState;
            _session.LobbyStateChanged -= OnLobbyStateChanged;
            _session.Disconnected -= OnDisconnected;
        }
    }

    public override void _Process(double delta)
    {
        if (_game is null)
        {
            return;
        }

        _pingLabel.Text = $"{_session.PingMs} ms";

        if (_inCountdown)
        {
            _countdownRemaining -= delta;
            if (_countdownRemaining <= 0.0)
            {
                _inCountdown = false;
                _countdownOverlay.Visible = false;
                _session.MarkPlayingStarted();
                _audio.StartBgm(fastTempo: false);
                SyncInputEnabled();
                SendSnapshotNow();
            }
            else
            {
                var sec = (int)Math.Ceiling(_countdownRemaining);
                _countdownLabel.Text = sec.ToString();
            }

            return;
        }

        if (_resultVisible)
        {
            return;
        }

        if (_game.IsGameOver)
        {
            if (!_localTopOutSent)
            {
                HandleLocalGameOver();
            }

            return;
        }

        if (!_settingsPanel.Visible)
        {
            _input.Tick(delta);
        }

        _game.Tick(delta, !_settingsPanel.Visible && _input.DasArr.IsSoftDropHeld, _settings.SoftDropFactor);
        _session.UpdateLocalScoreCache(_game.Score, _game.LinesCleared);

        // R15 danger tempo联动
        var fastTempo = _game.GetEffectiveDangerRow() >= TetrisGame.DangerLevel1Row
            || _game.IsNextSpawnBlocked();
        _audio.SetDangerTempo(fastTempo);
        ArcadeTheme.UpdateBackgroundShader(_bgRect, GetNormalizedDangerLevel());

        _snapshotTimer += delta;
        if (_snapshotTimer >= SnapshotIntervalSec)
        {
            _snapshotTimer = 0;
            SendSnapshotNow();
        }

        RefreshHud();
    }

    private void OnMatchStarted(MatchStartMessage start)
    {
        BeginRound(start);
    }

    private void BeginRound(in MatchStartMessage start)
    {
        _resultVisible = false;
        _resultOverlay.Visible = false;
        _localTopOutSent = false;
        _snapshotTimer = 0;
        _input.ResetAll();

        var mySeed = _session.IsHost ? start.SeedPlayer0 : start.SeedPlayer1;
        var comboTimeoutSec = start.ComboTimeoutMs == 0 ? 0.0 : start.ComboTimeoutMs / 1000.0;

        _game = new TetrisGame(
            GameMode.Versus,
            mySeed,
            garbageSeed: SeedHelper.CreateSeed(),
            comboTimeoutSeconds: comboTimeoutSec);
        _game.PieceLocked += OnPieceLocked;
        _game.GameEnded += OnGameEnded;

        _boardRenderer.BindGame(_game);
        // R15: _Process skips danger updates during countdown, so clear the previous round's red pulse now.
        ArcadeTheme.UpdateBackgroundShader(_bgRect, GetNormalizedDangerLevel());
        _opponentBoard.ResetBoard();
        _garbageGauge.UpdateFromQueue(_game.Garbage);
        _statsCard.SetExpanded(false);
        _statsCard.SetPrimarySub(null, null);

        _inCountdown = true;
        _countdownRemaining = Math.Max(0.5, start.CountdownMs / 1000.0);
        _countdownOverlay.Visible = true;
        _countdownLabel.Text = ((int)Math.Ceiling(_countdownRemaining)).ToString();

        _audio.StopBgm();
        UpdateMatchTitle();
        SyncInputEnabled();
        RefreshHud();
    }

    private void OnSystemAction(GameInputAction action)
    {
        if (action == GameInputAction.Pause && _settingsPanel.Visible)
        {
            _settingsPanel.Visible = false;
            SyncInputEnabled();
        }
    }

    private void OnGameplayAction(GameInputAction action)
    {
        if (_game is null || _inCountdown || _resultVisible || _settingsPanel.Visible || _game.IsGameOver)
        {
            return;
        }

        switch (action)
        {
            case GameInputAction.SoftDrop:
                if (_game.TrySoftDropStep()) _audio.PlaySfx(SfxKind.SoftDrop);
                break;
            case GameInputAction.HardDrop:
                var before = _game.Active;
                var ghostY = _game.GetGhostY();
                _boardRenderer.NotifyHardDrop(before, ghostY);
                _game.HardDrop();
                _audio.PlaySfx(SfxKind.HardDrop);
                RefreshHud();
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
                    SendSnapshotNow();
                }

                break;
        }
    }

    private void OnPieceLocked(ClearResult result)
    {
        if (_game is null)
        {
            return;
        }

        _boardRenderer.NotifyClear(result);

        // R14: Countering cyan shield burst
        if (result.CancelledGarbage > 0)
        {
            _garbageGauge.TriggerCounterFlash(result.CancelledGarbage);
            _fxOverlay.SpawnCounterShield(_garbageGauge.GlobalPosition + _garbageGauge.Size * 0.5f, result.CancelledGarbage);
        }

        // R14: Outgoing attack arcing projectile to opponent mini-board
        if (result.OutgoingAttack > 0)
        {
            var reason = ResolveAttackReason(result);
            _session.SendGarbageAttack(result.OutgoingAttack, result.OutgoingHoleColumn, reason);

            var fromPos = _boardRenderer.GlobalPosition + _boardRenderer.Size * 0.5f;
            var toPos = _opponentBoard.GetBoardCenterGlobal();
            _fxOverlay.SpawnOutgoingAttack(
                fromPos,
                toPos,
                result.OutgoingAttack,
                reason,
                onArrive: () => _opponentBoard.TriggerHitFlash());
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

        if (result.IsBackToBack) _audio.PlaySfx(SfxKind.BackToBack);
        if (result.Combo >= 1) _audio.PlayCombo(result.Combo);

        _session.UpdateLocalScoreCache(_game.Score, _game.LinesCleared);
        SendSnapshotNow();
    }

    private void OnGameEnded(GameEndReason reason)
    {
        _ = reason;
        HandleLocalGameOver();
    }

    private void HandleLocalGameOver()
    {
        if (_game is null || _localTopOutSent)
        {
            return;
        }

        _localTopOutSent = true;
        _session.UpdateLocalScoreCache(_game.Score, _game.LinesCleared);
        RefreshHud();
        SendSnapshotNow();
        _audio.StopBgm();
        _audio.PlaySfx(SfxKind.GameOver);
        SyncInputEnabled();
        var elapsedMs = (int)Math.Round(_game.ElapsedSeconds * 1000.0);
        _session.NotifyLocalTopOut(_game.Score, _game.LinesCleared, elapsedMs);
    }

    private void OnOpponentSnapshot(BoardSnapshotMessage snapshot)
    {
        _opponentBoard.ApplySnapshot(snapshot);
    }

    private void OnGarbageAttackReceived(GarbageAttackMessage atk)
    {
        if (_game is null || _game.IsGameOver)
        {
            return;
        }

        _game.ReceiveGarbage(atk.Lines, atk.HoleColumn);
        _garbageGauge.TriggerIncomingFlash();
        _fxOverlay.SpawnIncomingPulse(_garbageGauge.GlobalPosition + _garbageGauge.Size * 0.5f, atk.Lines);
        _audio.PlaySfx(SfxKind.GarbageWarn);
    }

    private void OnMatchResultReceived(MatchResultMessage res)
    {
        _inCountdown = false;
        _countdownOverlay.Visible = false;
        _resultVisible = true;
        _audio.StopBgm();
        SyncInputEnabled();
        UpdateMatchTitle();

        var isDraw = res.WinnerPlayerId == MatchResultMessage.DrawWinnerId;
        var iWon = !isDraw && res.WinnerPlayerId == _session.LocalPlayerId;
        _audio.PlaySfx(iWon ? SfxKind.SprintWin : SfxKind.GameOver);

        if (res.Reason == MatchResultReason.Disconnect)
        {
            _resultTitle.Text = "对手已断开连接";
            _resultTitle.AddThemeColorOverride("font_color", ThemePalette.WarnOrange);
            _resultSubtitle.Text = $"第 {res.CurrentRound}/{res.TotalRounds} 局终止 · 判定你获胜";
            _continueBtn.Visible = false;
            _resultWaitLabel.Text = "请返回大厅重新开房或搜索对手。";
        }
        else if (!res.IsSeriesFinal)
        {
            // R16 Inter-round dual summary
            _resultTitle.Text = isDraw ? "本局平局！" : (iWon ? "本局胜利！" : "本局惜败");
            _resultTitle.AddThemeColorOverride("font_color", isDraw ? ThemePalette.WarnYellow : (iWon ? ThemePalette.AccentGold : ThemePalette.DangerRed));
            _resultSubtitle.Text = $"第 {res.CurrentRound} / {res.TotalRounds} 局结算  ·  总比分  {res.Wins0} : {res.Wins1}";
            _continueBtn.Visible = true;
            _continueBtn.Text = "继续下一局";
            _continueBtn.Disabled = false;
            RefreshResultWaitState();
        }
        else
        {
            // R16 Final series summary
            var seriesWinner = res.Wins0 > res.Wins1 ? (byte)0 : (res.Wins1 > res.Wins0 ? (byte)1 : MatchResultMessage.DrawWinnerId);
            var seriesDraw = seriesWinner == MatchResultMessage.DrawWinnerId;
            var iWonSeries = !seriesDraw && seriesWinner == _session.LocalPlayerId;
            _resultTitle.Text = seriesDraw ? "最终平局！" : (iWonSeries ? "系列赛总冠军！" : "系列赛结束");
            _resultTitle.AddThemeColorOverride("font_color", seriesDraw ? ThemePalette.WarnYellow : (iWonSeries ? ThemePalette.AccentGold : ThemePalette.DangerRed));
            _resultSubtitle.Text = $"打满 {res.TotalRounds} 局  ·  最终胜场  {res.Wins0} : {res.Wins1}";
            _continueBtn.Visible = true;
            _continueBtn.Text = "再来一轮";
            _continueBtn.Disabled = false;
            RefreshResultWaitState();
        }

        var name0 = _session.IsHost ? $"{_session.LocalPlayerName} (你)" : _session.RemotePlayerName;
        var name1 = _session.IsHost ? _session.RemotePlayerName : $"{_session.LocalPlayerName} (你)";

        if (!res.IsSeriesFinal)
        {
            _resultP0Stats.Text = $"{name0}\n本局胜场: {res.Wins0}\n本局得分: {res.Score0:N0}\n本局消行: {res.Lines0}";
            _resultP1Stats.Text = $"{name1}\n本局胜场: {res.Wins1}\n本局得分: {res.Score1:N0}\n本局消行: {res.Lines1}";
        }
        else
        {
            _resultP0Stats.Text = $"{name0}\n总胜场: {res.Wins0}\n累计得分: {_session.SeriesScore0:N0}\n累计消行: {_session.SeriesLines0}";
            _resultP1Stats.Text = $"{name1}\n总胜场: {res.Wins1}\n累计得分: {_session.SeriesScore1:N0}\n累计消行: {_session.SeriesLines1}";
        }

        _resultOverlay.Visible = true;
        var showVictoryBadge = res.Reason == MatchResultReason.Disconnect
            || (!res.IsSeriesFinal && iWon)
            || (res.IsSeriesFinal && res.Wins0 != res.Wins1 && ((res.Wins0 > res.Wins1 ? (byte)0 : (byte)1) == _session.LocalPlayerId));
        var showKoBadge = res.Reason != MatchResultReason.Disconnect && !isDraw && !showVictoryBadge;
        var badgeTex = showVictoryBadge
            ? ArcadeTheme.GetResultBadge("victory")
            : showKoBadge
                ? ArcadeTheme.GetResultBadge("ko")
                : null;
        _resultBadgeRect.Texture = badgeTex;
        _resultBadgeRect.Visible = badgeTex is not null;
        ArcadeTheme.AnimateModalPopIn(_resultPanel);
    }

    private float GetNormalizedDangerLevel() => _boardRenderer.CurrentDangerLevel switch
    {
        2 => 1.0f,
        1 => 0.55f,
        _ => 0f,
    };

    private void RefreshResultWaitState()
    {
        if (!_continueBtn.Visible)
        {
            return;
        }

        _continueBtn.Disabled = _session.LocalContinue;
        if (_session.LocalContinue && !_session.RemoteContinue)
        {
            _resultWaitLabel.Text = "你已准备继续，等待对手点击继续…";
        }
        else if (!_session.LocalContinue && _session.RemoteContinue)
        {
            _resultWaitLabel.Text = "对手已点击继续，请点击按钮开始！";
        }
        else if (_session.LocalContinue && _session.RemoteContinue)
        {
            _resultWaitLabel.Text = "双方均已确认，即将开局…";
        }
        else
        {
            _resultWaitLabel.Text = "需双方都点击继续后才会开始。";
        }
    }

    private void OnLobbyStateChanged()
    {
        if (_session.Phase == SessionPhase.Lobby)
        {
            _audio.StopBgm();
            GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
        }
    }

    private void OnDisconnected(string reason)
    {
        _ = reason;
        _audio.StopBgm();
        GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
    }

    private void SendSnapshotNow()
    {
        if (_game is null)
        {
            return;
        }

        _game.Board.PackNibbles(_nibbleScratch);
        byte flags = 0;
        if (_game.IsBackToBackActive) flags |= BoardSnapshotMessage.FlagBackToBack;
        if (_game.HoldPiece.HasValue) flags |= BoardSnapshotMessage.FlagHasHold;

        var msg = new BoardSnapshotMessage(
            ++_snapshotSeq,
            (uint)Math.Max(0, _game.Score),
            (ushort)Math.Clamp(_game.LinesCleared, 0, ushort.MaxValue),
            (short)Math.Clamp(_game.Combo, short.MinValue, short.MaxValue),
            (byte)Math.Clamp(_game.Garbage.TotalLines, 0, 255),
            flags,
            _game.HoldPiece.HasValue ? (byte)_game.HoldPiece.Value : (byte)0,
            (byte)_game.Active.Type,
            (byte)_game.Active.Rotation,
            (sbyte)Math.Clamp(_game.Active.X, sbyte.MinValue, sbyte.MaxValue),
            (sbyte)Math.Clamp(_game.Active.Y, sbyte.MinValue, sbyte.MaxValue),
            _nibbleScratch);

        _session.SendBoardSnapshot(msg);
    }

    private static AttackReasonCode ResolveAttackReason(in ClearResult result)
    {
        if (result.IsPerfectClear) return AttackReasonCode.PerfectClear;
        if (result.TSpin == TSpinKind.Full) return AttackReasonCode.TSpin;
        if (result.TSpin == TSpinKind.Mini) return AttackReasonCode.TSpinMini;
        if (result.LinesCleared == 4) return AttackReasonCode.Tetris;
        return AttackReasonCode.Normal;
    }

    private void UpdateMatchTitle()
    {
        var myWins = _session.IsHost ? _session.Wins0 : _session.Wins1;
        var oppWins = _session.IsHost ? _session.Wins1 : _session.Wins0;
        _matchTitleLabel.Text = $"1v1 · 第 {_session.CurrentRound}/{_session.TotalRounds} 局  ·  {myWins} : {oppWins}";
    }

    private void SyncInputEnabled()
    {
        var enabled = !_inCountdown && !_resultVisible && !_settingsPanel.Visible && (_game is not null && !_game.IsGameOver);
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

        // Main board always stays full-height; opponent mini-board expands downward when virtual pad is hidden.
        _playRow.AddThemeConstantOverride("separation", showPad ? 12 : 14);
        _boardRenderer.CustomMinimumSize = new Vector2(showPad ? 344f : 356f, 648f);
        _garbageGauge.CustomMinimumSize = new Vector2(36f, 624f);
        _nextPreview.CustomMinimumSize = new Vector2(136f, 380f);

        var oppScale = Math.Clamp(_settings.OpponentScale, 0.75f, 1.35f);
        if (showPad)
        {
            // Above enlarged right 4 virtual icon buttons + custom user offset/scale
            var w = 240f * oppScale;
            var h = 328f * oppScale;
            _opponentBoard.OffsetRight = -16f + _settings.OpponentOffsetX;
            _opponentBoard.OffsetLeft = _opponentBoard.OffsetRight - w;
            _opponentBoard.OffsetTop = 8f + _settings.OpponentOffsetY;
            _opponentBoard.OffsetBottom = _opponentBoard.OffsetTop + h;
        }
        else
        {
            // Expanded downward when gamepad/PC hides virtual buttons + custom user offset/scale
            var w = 296f * oppScale;
            var h = 508f * oppScale;
            _opponentBoard.OffsetRight = -20f + _settings.OpponentOffsetX;
            _opponentBoard.OffsetLeft = _opponentBoard.OffsetRight - w;
            _opponentBoard.OffsetTop = 8f + _settings.OpponentOffsetY;
            _opponentBoard.OffsetBottom = _opponentBoard.OffsetTop + h;
        }
    }

    private void RefreshHud()
    {
        if (_game is null)
        {
            return;
        }

        _holdPreview.SetSinglePiece(_game.HoldPiece, _game.HoldUsedThisTurn);

        Span<PieceType> nextBuf = stackalloc PieceType[TetrisGame.NextPreviewCount];
        _game.CopyNext(nextBuf);
        _nextPreview.SetPieces(nextBuf);

        _garbageGauge.UpdateFromQueue(_game.Garbage);

        var elapsedMs = (int)Math.Round(_game.ElapsedSeconds * 1000.0);
        _timerLabel.Text = MainMenuController.FormatTimeMs(elapsedMs);
        _statsCard.SetScore(_game.Score);
        _linesVal.Text = _game.LinesCleared.ToString();

        var pps = _game.ElapsedSeconds > 0.05 ? _game.PiecesPlaced / _game.ElapsedSeconds : 0.0;
        _ppsVal.Text = $"{pps:F2}";
        _tspinVal.Text = _game.TSpinCount.ToString();
        _comboVal.Text = _game.Combo >= 1
            ? $"×{_game.Combo}" + (_game.IsBackToBackActive ? " B2B" : "")
            : (_game.IsBackToBackActive ? "B2B" : "--");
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

        var backBtn = ThemePalette.MakeStyledButton("返回大厅", ThemePalette.TextMuted, 17);
        backBtn.CustomMinimumSize = new Vector2(114f, 42f);
        backBtn.Pressed += () =>
        {
            _audio.StopBgm();
            _session.ReturnToLobby();
            GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
        };
        topBar.AddChild(backBtn);

        _matchTitleLabel = new Label
        {
            Text = "1v1 VERSUS",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_matchTitleLabel, 24, ThemePalette.AccentGold, outlineSize: 4);
        topBar.AddChild(_matchTitleLabel);

        _inputModeLabel = new Label
        {
            Text = "键盘",
            CustomMinimumSize = new Vector2(82f, 0f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_inputModeLabel, 17, ThemePalette.TextMuted, outlineSize: 3);
        topBar.AddChild(_inputModeLabel);

        _pingLabel = new Label
        {
            Text = "0 ms",
            CustomMinimumSize = new Vector2(76f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_pingLabel, 16, ThemePalette.TextMuted, outlineSize: 2);
        topBar.AddChild(_pingLabel);

        _timerLabel = new Label
        {
            Text = "00:00.00",
            CustomMinimumSize = new Vector2(124f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_timerLabel, 24, ThemePalette.CounterCyan, outlineSize: 4);
        topBar.AddChild(_timerLabel);

        var settingsBtn = ThemePalette.MakeStyledButton("设置", ThemePalette.BorderAccent, 17);
        settingsBtn.CustomMinimumSize = new Vector2(84f, 42f);
        settingsBtn.Pressed += () =>
        {
            _settingsPanel.Open(_settings);
            SyncInputEnabled();
        };
        topBar.AddChild(settingsBtn);

        // Play Area (DESIGN.md §6.1)
        var playArea = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(playArea);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        center.MouseFilter = MouseFilterEnum.Ignore;
        playArea.AddChild(center);

        _playRow = new HBoxContainer();
        _playRow.AddThemeConstantOverride("separation", 12);
        center.AddChild(_playRow);

        _holdPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(126f, 114f),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _holdPreview.Configure("HOLD", 22f);
        _playRow.AddChild(_holdPreview);

        _garbageGauge = new GarbageGauge { CustomMinimumSize = new Vector2(36f, 624f) };
        _playRow.AddChild(_garbageGauge);

        _boardRenderer = new BoardRenderer { CustomMinimumSize = new Vector2(344f, 648f) };
        _playRow.AddChild(_boardRenderer);

        _nextPreview = new PiecePreviewControl
        {
            CustomMinimumSize = new Vector2(136f, 380f),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _nextPreview.Configure("NEXT 1-4", 20f);
        _playRow.AddChild(_nextPreview);

        // Top-left: default-collapsed score card
        _topLeft = new VBoxContainer
        {
            OffsetLeft = 24f,
            OffsetTop = 8f,
            OffsetRight = 258f,
        };
        _topLeft.AddThemeConstantOverride("separation", 10);
        playArea.AddChild(_topLeft);

        _statsCard = new CollapsibleStatsCard { Name = "CollapsibleStatsCard" };
        _linesVal = _statsCard.AddDetailItem("LINES", "0", ThemePalette.TextPrimary);
        _ppsVal = _statsCard.AddDetailItem("PPS", "0.00", ThemePalette.TextPrimary);
        _tspinVal = _statsCard.AddDetailItem("T-SPIN", "0", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.25f));
        _comboVal = _statsCard.AddDetailItem("COMBO", "--", ThemePalette.WarnYellow);
        _topLeft.AddChild(_statsCard);

        // Top-right: Opponent mini-board
        _opponentBoard = new OpponentBoardRenderer
        {
            Name = "OpponentBoardRenderer",
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
        };
        playArea.AddChild(_opponentBoard);

        // R14 Attack FX Overlay
        _fxOverlay = new AttackFxOverlay { Name = "AttackFxOverlay" };
        AddChild(_fxOverlay);

        // R6 Virtual Touch Pad
        _virtualPad = new VirtualPad { Name = "VirtualPad", Visible = false };
        AddChild(_virtualPad);

        // Countdown Overlay
        _countdownOverlay = new CenterContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _countdownOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
        _countdownLabel = new Label
        {
            Text = "3",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_countdownLabel, 116, ThemePalette.AccentGold, outlineSize: 8);
        _countdownOverlay.AddChild(_countdownLabel);
        AddChild(_countdownOverlay);

        // R16 Inter-round & Final Series Result Overlay
        _resultOverlay = new Control { Visible = false };
        _resultOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_resultOverlay);

        var dim = new ColorRect { Color = new Color(0.03f, 0.04f, 0.14f, 0.76f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        _resultOverlay.AddChild(dim);

        var resCenter = new CenterContainer();
        resCenter.SetAnchorsPreset(LayoutPreset.FullRect);
        _resultOverlay.AddChild(resCenter);

        _resultPanel = new PanelContainer { CustomMinimumSize = new Vector2(860f, 540f) };
        _resultPanel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 16, contentPadY: 16));
        resCenter.AddChild(_resultPanel);

        var resMargin = new MarginContainer();
        resMargin.AddThemeConstantOverride("margin_left", 30);
        resMargin.AddThemeConstantOverride("margin_right", 30);
        resMargin.AddThemeConstantOverride("margin_top", 22);
        resMargin.AddThemeConstantOverride("margin_bottom", 22);
        _resultPanel.AddChild(resMargin);

        var rv = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        rv.AddThemeConstantOverride("separation", 14);
        resMargin.AddChild(rv);

        _resultBadgeRect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0f, 110f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rv.AddChild(_resultBadgeRect);

        _resultTitle = new Label { Text = "本局结算", HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(_resultTitle, 38, ThemePalette.AccentGold, outlineSize: 5);
        rv.AddChild(_resultTitle);

        _resultSubtitle = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(_resultSubtitle, 23, ThemePalette.CounterCyan, outlineSize: 3);
        rv.AddChild(_resultSubtitle);

        var compareRow = new HBoxContainer();
        compareRow.AddThemeConstantOverride("separation", 24);
        rv.AddChild(compareRow);

        _resultP0Stats = AddResultPlayerCard(compareRow, ThemePalette.GetPieceColor(PieceType.I));
        _resultP1Stats = AddResultPlayerCard(compareRow, ThemePalette.WarnOrange);

        _resultWaitLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _resultWaitLabel.AddThemeFontSizeOverride("font_size", 19);
        _resultWaitLabel.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        rv.AddChild(_resultWaitLabel);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 22);
        rv.AddChild(btnRow);

        _continueBtn = ThemePalette.MakeStyledButton("继续下一局", ThemePalette.GetPieceColor(PieceType.I), 23);
        _continueBtn.CustomMinimumSize = new Vector2(260f, 60f);
        _continueBtn.Pressed += () =>
        {
            _audio.PlaySfx(SfxKind.UiClick);
            _session.RequestContinueOrRematch();
        };
        btnRow.AddChild(_continueBtn);

        _returnLobbyBtn = ThemePalette.MakeStyledButton("返回大厅", ThemePalette.TextMuted, 21);
        _returnLobbyBtn.CustomMinimumSize = new Vector2(200f, 60f);
        _returnLobbyBtn.Pressed += () =>
        {
            _audio.StopBgm();
            _session.ReturnToLobby();
            GetTree().ChangeSceneToFile("res://Scenes/LanLobby.tscn");
        };
        btnRow.AddChild(_returnLobbyBtn);
    }

    private static Label AddResultPlayerCard(HBoxContainer parent, Color accent)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", ThemePalette.MakeFlatPanelStyle(Color.Color8(12, 16, 40, 220), accent, 2, 12));
        parent.AddChild(panel);

        var m = new MarginContainer();
        m.AddThemeConstantOverride("margin_left", 22);
        m.AddThemeConstantOverride("margin_right", 22);
        m.AddThemeConstantOverride("margin_top", 18);
        m.AddThemeConstantOverride("margin_bottom", 18);
        panel.AddChild(m);

        var lbl = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(lbl, 23, Colors.White, outlineSize: 3);
        m.AddChild(lbl);
        return lbl;
    }
}
