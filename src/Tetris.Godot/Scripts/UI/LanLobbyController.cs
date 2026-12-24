using Godot;
using Tetris.Core.Model;
using Tetris.Core.Protocol;
using Tetris.Godot.Audio;
using Tetris.Godot.Network;
using Tetris.Godot.Persistence;
using Tetris.Godot.Render;

namespace Tetris.Godot.UI;

/// <summary>
/// LAN 1v1 lobby supporting UDP auto-discovery (R3), manual IP fallback,
/// configurable Combo timeout & R16 multi-round series (1/5/10/15/20, default 5),
/// and Ready handshake before launching VersusMatch.tscn.
/// </summary>
public sealed partial class LanLobbyController : Control
{
    private SettingsData _settings = null!;
    private AudioController _audio = null!;
    private LanDiscovery _discovery = null!;
    private ENetMatchSession _session = null!;

    private Control _browseView = null!;
    private Control _roomView = null!;

    private LineEdit _nickEdit = null!;
    private LineEdit _roomNameEdit = null!;
    private OptionButton _comboOpt = null!;
    private OptionButton _roundsOpt = null!;
    private CheckButton _sameSeedToggle = null!;
    private LineEdit _manualIpEdit = null!;
    private LineEdit _manualPortEdit = null!;
    private VBoxContainer _roomListBox = null!;
    private Label _statusLabel = null!;

    private Label _roomTitleLabel = null!;
    private Label _roomMetaLabel = null!;
    private Label _hostCardName = null!;
    private Label _hostCardReady = null!;
    private Label _guestCardName = null!;
    private Label _guestCardReady = null!;
    private Button _readyBtn = null!;
    private Label _localIpsLabel = null!;
    private PanelContainer _roomPanel = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _settings = SettingsStore.Load();
        ArcadeTheme.ApplySettings(_settings);

        _audio = new AudioController { Name = "AudioController" };
        AddChild(_audio);
        _audio.ApplySettings(_settings);

        _discovery = new LanDiscovery { Name = "LanDiscovery" };
        _discovery.RoomsChanged += RebuildRoomList;
        AddChild(_discovery);

        _session = GameSessionArgs.AcquireLanSession(GetTree());
        _session.LobbyStateChanged += OnLobbyStateChanged;
        _session.MatchStarted += OnMatchStarted;
        _session.Disconnected += OnDisconnected;

        BuildUi();
        RefreshLocalIps();

        if (_session.Phase == SessionPhase.Lobby)
        {
            ShowRoomView();
            if (_session.IsHost)
            {
                _discovery.StartHostingBeacon(_session.BuildCurrentBeacon());
            }
        }
        else
        {
            ShowBrowseView();
            StartDiscoveryListener();
        }
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_session))
        {
            _session.LobbyStateChanged -= OnLobbyStateChanged;
            _session.MatchStarted -= OnMatchStarted;
            _session.Disconnected -= OnDisconnected;
        }
    }

    private void StartDiscoveryListener()
    {
        if (!_discovery.StartListening(out var err) && err is not null)
        {
            SetStatus(err, ThemePalette.WarnOrange);
        }
        else
        {
            SetStatus("正在扫描局域网与热点房间… (支持同 Wi-Fi / 热点直连)", ThemePalette.TextMuted);
        }

        RebuildRoomList();
    }

    private void RefreshLocalIps()
    {
        var ips = LanDiscovery.GetLocalIPv4Addresses();
        _localIpsLabel.Text = ips.Count > 0
            ? $"本机 IP: {string.Join(" / ", ips)}"
            : "本机 IP: 未检测到活跃 IPv4";
    }

    private void OnCreateRoomPressed()
    {
        _audio.PlaySfx(SfxKind.UiClick);
        var nick = string.IsNullOrWhiteSpace(_nickEdit.Text) ? "房主" : _nickEdit.Text.Trim();
        var roomName = string.IsNullOrWhiteSpace(_roomNameEdit.Text) ? $"{nick}的房间" : _roomNameEdit.Text.Trim();
        var comboMs = (ushort)_comboOpt.GetSelectedId();
        var totalRounds = (byte)_roundsOpt.GetSelectedId();
        var useSameSeed = _sameSeedToggle.ButtonPressed;

        if (!_session.StartHost(nick, roomName, ProtocolConstants.GamePort, comboMs, totalRounds, out var err, useSameSeed))
        {
            SetStatus(err ?? "创建房间失败", ThemePalette.DangerRed);
            return;
        }

        _discovery.StopListening();
        _discovery.StartHostingBeacon(_session.BuildCurrentBeacon());
        ShowRoomView();
        SetStatus("房间已创建，等待对手加入… (可让对手在列表发现或手动输入本机 IP)", ThemePalette.CounterCyan);
    }

    private void JoinRoomCandidates(IReadOnlyList<string> candidateIps, int port)
    {
        _audio.PlaySfx(SfxKind.UiClick);
        var nick = string.IsNullOrWhiteSpace(_nickEdit.Text) ? "客机" : _nickEdit.Text.Trim();
        if (!_session.ConnectToHostCandidates(candidateIps, port, nick, out var err))
        {
            SetStatus(err ?? "连接失败", ThemePalette.DangerRed);
            return;
        }

        var summary = candidateIps.Count > 1
            ? $"{candidateIps[0]} 等 {candidateIps.Count} 个网卡地址"
            : candidateIps[0];
        SetStatus($"正在并行尝试连接 {summary}:{port} …", ThemePalette.AccentGold);
    }

    private void OnManualJoinPressed()
    {
        var ip = _manualIpEdit.Text.Trim();
        if (!int.TryParse(_manualPortEdit.Text.Trim(), out var port) || port < 1024 || port > 65535)
        {
            port = ProtocolConstants.GamePort;
        }

        JoinRoomCandidates([ip], port);
    }

    private void OnReadyPressed()
    {
        _audio.PlaySfx(SfxKind.UiClick);
        _session.SetLocalReady(!_session.LocalReady);
    }

    private void OnLeaveRoomPressed()
    {
        _audio.PlaySfx(SfxKind.UiClick);
        _discovery.StopHostingBeacon();
        _session.CloseSession();
        ShowBrowseView();
        StartDiscoveryListener();
    }

    private void OnBackToMenuPressed()
    {
        _audio.PlaySfx(SfxKind.UiClick);
        _discovery.StopHostingBeacon();
        _discovery.StopListening();
        GameSessionArgs.DisposeLanSession();
        GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
    }

    private void OnLobbyStateChanged()
    {
        if (_session.Phase == SessionPhase.Lobby)
        {
            _discovery.StopListening();
            if (_session.IsHost)
            {
                _discovery.UpdateBeacon(_session.BuildCurrentBeacon());
            }

            ShowRoomView();
        }
    }

    private void OnMatchStarted(MatchStartMessage start)
    {
        _ = start;
        _discovery.StopHostingBeacon();
        _discovery.StopListening();
        GetTree().ChangeSceneToFile("res://Scenes/VersusMatch.tscn");
    }

    private void OnDisconnected(string reason)
    {
        _discovery.StopHostingBeacon();
        ShowBrowseView();
        StartDiscoveryListener();
        SetStatus($"已断开: {reason}", ThemePalette.DangerRed);
    }

    private void ShowBrowseView()
    {
        _browseView.Visible = true;
        _roomView.Visible = false;
    }

    private void ShowRoomView()
    {
        var wasVisible = _roomView.Visible;
        _browseView.Visible = false;
        _roomView.Visible = true;
        if (!wasVisible)
        {
            ArcadeTheme.AnimateModalPopIn(_roomPanel);
        }

        var comboText = _session.ComboTimeoutMs == 0 ? "无限时" : $"{_session.ComboTimeoutMs / 1000.0:F1} 秒";
        var seedText = _session.UseSameSeed ? "同随机种子" : "独立随机种子";
        _roomTitleLabel.Text = _session.IsHost
            ? $"房间: {_session.RoomName} (你是房主)"
            : $"已加入 {_session.RemotePlayerName} 的房间 (客机)";
        _roomMetaLabel.Text = _session.IsHost
            ? $"赛制: {_session.TotalRounds} 局连打  ·  Combo: {comboText}  ·  {seedText}  ·  端口: {_session.GamePort}"
            : $"等待双方准备后由房主同步赛制与开局  ·  端口: {_session.GamePort}";

        if (_session.IsHost)
        {
            _hostCardName.Text = $"{_session.LocalPlayerName} (你 · 房主)";
            _hostCardReady.Text = _session.LocalReady ? "已准备" : "未准备";
            _hostCardReady.AddThemeColorOverride("font_color", _session.LocalReady ? ThemePalette.CounterCyan : ThemePalette.TextMuted);

            if (_session.HasRemotePeer)
            {
                _guestCardName.Text = $"{_session.RemotePlayerName} (客机)";
                _guestCardReady.Text = _session.RemoteReady ? "已准备" : "未准备";
                _guestCardReady.AddThemeColorOverride("font_color", _session.RemoteReady ? ThemePalette.CounterCyan : ThemePalette.WarnYellow);
            }
            else
            {
                _guestCardName.Text = "等待对手加入…";
                _guestCardReady.Text = "空位";
                _guestCardReady.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
            }
        }
        else
        {
            _hostCardName.Text = $"{_session.RemotePlayerName} (房主)";
            _hostCardReady.Text = _session.RemoteReady ? "已准备" : "未准备";
            _hostCardReady.AddThemeColorOverride("font_color", _session.RemoteReady ? ThemePalette.CounterCyan : ThemePalette.WarnYellow);

            _guestCardName.Text = $"{_session.LocalPlayerName} (你 · 客机)";
            _guestCardReady.Text = _session.LocalReady ? "已准备" : "未准备";
            _guestCardReady.AddThemeColorOverride("font_color", _session.LocalReady ? ThemePalette.CounterCyan : ThemePalette.TextMuted);
        }

        _readyBtn.Disabled = !_session.HasRemotePeer;
        _readyBtn.Text = _session.LocalReady ? "取消准备" : "准备就绪";

        if (_session.HasRemotePeer)
        {
            SetStatus("双方都点击「准备就绪」后立即开始 3 秒倒计时！", ThemePalette.AccentGold);
        }
    }

    private void RebuildRoomList()
    {
        foreach (var child in _roomListBox.GetChildren())
        {
            child.QueueFree();
        }

        var rooms = _discovery.Rooms;
        if (rooms.Count == 0)
        {
            var empty = new Label
            {
                Text = "暂未发现局域网房间。\n请确保双方连接同一 Wi-Fi 或热点，或使用下方手动 IP 直连。",
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            empty.AddThemeFontSizeOverride("font_size", 18);
            empty.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
            _roomListBox.AddChild(empty);
            return;
        }

        foreach (var room in rooms)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 8, contentPadY: 6));
            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 18);
            margin.AddThemeConstantOverride("margin_right", 18);
            margin.AddThemeConstantOverride("margin_top", 12);
            margin.AddThemeConstantOverride("margin_bottom", 12);
            card.AddChild(margin);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            margin.AddChild(row);

            var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            info.AddThemeConstantOverride("separation", 4);
            var nameLbl = new Label { Text = $"{room.Beacon.RoomName}  ({room.Beacon.PlayerCount}/{room.Beacon.MaxPlayers})" };
            nameLbl.AddThemeFontSizeOverride("font_size", 21);
            nameLbl.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
            info.AddChild(nameLbl);

            var stateText = room.Beacon.State switch
            {
                RoomState.Lobby => "等待中",
                RoomState.Countdown => "倒计时",
                RoomState.Playing => "对战中",
                _ => "结算中",
            };
            var primaryIp = room.CandidateIps.Count > 0 ? room.CandidateIps[0] : "未知";
            var extraNicText = room.CandidateIps.Count > 1 ? $" (+{room.CandidateIps.Count - 1} 备用网卡)" : "";
            var detailLbl = new Label { Text = $"房主: {room.Beacon.HostName}  ·  {primaryIp}:{room.Beacon.GamePort}{extraNicText}  ·  {stateText}" };
            detailLbl.AddThemeFontSizeOverride("font_size", 15);
            detailLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
            info.AddChild(detailLbl);
            row.AddChild(info);

            var joinBtn = ThemePalette.MakeStyledButton("加入", ThemePalette.GetPieceColor(PieceType.I), 19);
            joinBtn.CustomMinimumSize = new Vector2(108f, 50f);
            joinBtn.Disabled = room.Beacon.State != RoomState.Lobby || room.Beacon.PlayerCount >= room.Beacon.MaxPlayers || room.CandidateIps.Count == 0;
            var targetIps = room.CandidateIps;
            var targetPort = room.Beacon.GamePort;
            joinBtn.Pressed += () => JoinRoomCandidates(targetIps, targetPort);
            row.AddChild(joinBtn);

            _roomListBox.AddChild(card);
        }
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.Text = text;
        _statusLabel.AddThemeColorOverride("font_color", color);
    }

    private void BuildUi()
    {
        var bg = ArcadeTheme.CreateArcadeBackground(isGameplay: false);
        AddChild(bg);

        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 10);
        AddChild(root);

        // Top Bar wrapped in subtle translucent indigo glass header strip
        var topStrip = new PanelContainer();
        topStrip.AddThemeStyleboxOverride("panel", ThemePalette.MakeFlatPanelStyle(Color.Color8(14, 18, 48, 178), ThemePalette.BorderAccent with { A = 0.28f }, 1, 0));
        root.AddChild(topStrip);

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
        backBtn.Pressed += OnBackToMenuPressed;
        topBar.AddChild(backBtn);

        var title = new Label
        {
            Text = "局域网 1v1 对战大厅",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(title, 28, ThemePalette.AccentGold, outlineSize: 4);
        topBar.AddChild(title);

        _localIpsLabel = new Label
        {
            Text = "本机 IP: --",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ArcadeTheme.ApplyArcadeTextStyle(_localIpsLabel, 17, ThemePalette.CounterCyan, outlineSize: 3);
        topBar.AddChild(_localIpsLabel);

        // Body Container
        var bodyMargin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        bodyMargin.AddThemeConstantOverride("margin_left", 36);
        bodyMargin.AddThemeConstantOverride("margin_right", 36);
        bodyMargin.AddThemeConstantOverride("margin_top", 8);
        bodyMargin.AddThemeConstantOverride("margin_bottom", 12);
        root.AddChild(bodyMargin);

        // Browse View (Host + Join)
        _browseView = new HBoxContainer();
        ((HBoxContainer)_browseView).AddThemeConstantOverride("separation", 24);
        bodyMargin.AddChild(_browseView);

        // Left: Host Room Card
        var hostPanel = new PanelContainer { CustomMinimumSize = new Vector2(420f, 0f) };
        hostPanel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 12, contentPadY: 12));
        _browseView.AddChild(hostPanel);

        var hm = new MarginContainer();
        hm.AddThemeConstantOverride("margin_left", 16);
        hm.AddThemeConstantOverride("margin_right", 16);
        hm.AddThemeConstantOverride("margin_top", 12);
        hm.AddThemeConstantOverride("margin_bottom", 12);
        hostPanel.AddChild(hm);

        var hv = new VBoxContainer();
        hv.AddThemeConstantOverride("separation", 10);
        hm.AddChild(hv);

        var hostTitle = new Label { Text = "创建房间 (房主)" };
        ArcadeTheme.ApplyArcadeTextStyle(hostTitle, 24, ThemePalette.GetPieceColor(PieceType.I), outlineSize: 4);
        hv.AddChild(hostTitle);

        _nickEdit = AddLabeledInput(hv, "玩家昵称", "Player");
        _roomNameEdit = AddLabeledInput(hv, "房间名称", "俄罗斯方块1v1");

        var comboLbl = new Label { Text = "Combo 连击限时" };
        comboLbl.AddThemeFontSizeOverride("font_size", 18);
        comboLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        hv.AddChild(comboLbl);

        _comboOpt = new OptionButton { CustomMinimumSize = new Vector2(0f, 44f) };
        _comboOpt.AddThemeFontSizeOverride("font_size", 18);
        _comboOpt.AddItem("2.0 秒 (默认)", 2000);
        _comboOpt.AddItem("3.0 秒", 3000);
        _comboOpt.AddItem("4.0 秒", 4000);
        _comboOpt.AddItem("关闭限时 (无限时)", 0);
        hv.AddChild(_comboOpt);

        var roundsLbl = new Label { Text = "连打盘数 (R16)" };
        roundsLbl.AddThemeFontSizeOverride("font_size", 18);
        roundsLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        hv.AddChild(roundsLbl);

        _roundsOpt = new OptionButton { CustomMinimumSize = new Vector2(0f, 44f) };
        _roundsOpt.AddThemeFontSizeOverride("font_size", 18);
        _roundsOpt.AddItem("5 局 (默认)", 5);
        _roundsOpt.AddItem("1 局", 1);
        _roundsOpt.AddItem("10 局", 10);
        _roundsOpt.AddItem("15 局", 15);
        _roundsOpt.AddItem("20 局", 20);
        hv.AddChild(_roundsOpt);

        _sameSeedToggle = new CheckButton
        {
            Text = "双方使用相同随机种子",
            ButtonPressed = true,
            FocusMode = FocusModeEnum.None,
        };
        _sameSeedToggle.AddThemeFontSizeOverride("font_size", 18);
        _sameSeedToggle.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        hv.AddChild(_sameSeedToggle);

        hv.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

        var createBtn = ThemePalette.MakeStyledButton("创建房间并等待加入", ThemePalette.GetPieceColor(PieceType.I), 22);
        createBtn.CustomMinimumSize = new Vector2(0f, 58f);
        createBtn.Pressed += OnCreateRoomPressed;
        hv.AddChild(createBtn);

        // Right: Auto-discovery List + Manual IP Fallback
        var joinPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        joinPanel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 12, contentPadY: 12));
        _browseView.AddChild(joinPanel);

        var jm = new MarginContainer();
        jm.AddThemeConstantOverride("margin_left", 16);
        jm.AddThemeConstantOverride("margin_right", 16);
        jm.AddThemeConstantOverride("margin_top", 12);
        jm.AddThemeConstantOverride("margin_bottom", 12);
        joinPanel.AddChild(jm);

        var jv = new VBoxContainer();
        jv.AddThemeConstantOverride("separation", 10);
        jm.AddChild(jv);

        var joinHeader = new HBoxContainer();
        var joinTitle = new Label
        {
            Text = "局域网自动发现房间 (UDP 47888)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        ArcadeTheme.ApplyArcadeTextStyle(joinTitle, 24, ThemePalette.GetPieceColor(PieceType.T).Lightened(0.22f), outlineSize: 4);
        joinHeader.AddChild(joinTitle);

        var refreshBtn = ThemePalette.MakeStyledButton("刷新", ThemePalette.BorderAccent, 18);
        refreshBtn.CustomMinimumSize = new Vector2(90f, 42f);
        refreshBtn.Pressed += () =>
        {
            RefreshLocalIps();
            RebuildRoomList();
        };
        joinHeader.AddChild(refreshBtn);
        jv.AddChild(joinHeader);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        jv.AddChild(scroll);

        _roomListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _roomListBox.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_roomListBox);

        jv.AddChild(new HSeparator());

        var manualLbl = new Label { Text = "手动 IP 直连 (路由器禁广播 / 热点隔离兜底)" };
        manualLbl.AddThemeFontSizeOverride("font_size", 17);
        manualLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        jv.AddChild(manualLbl);

        var manualRow = new HBoxContainer();
        manualRow.AddThemeConstantOverride("separation", 10);
        _manualIpEdit = new LineEdit
        {
            PlaceholderText = "房主 IP (如 192.168.43.1 或 127.0.0.1)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 46f),
        };
        _manualIpEdit.AddThemeFontSizeOverride("font_size", 18);
        manualRow.AddChild(_manualIpEdit);

        _manualPortEdit = new LineEdit
        {
            Text = ProtocolConstants.GamePort.ToString(),
            CustomMinimumSize = new Vector2(106f, 46f),
        };
        _manualPortEdit.AddThemeFontSizeOverride("font_size", 18);
        manualRow.AddChild(_manualPortEdit);

        var directBtn = ThemePalette.MakeStyledButton("直连", ThemePalette.WarnOrange, 19);
        directBtn.CustomMinimumSize = new Vector2(106f, 46f);
        directBtn.Pressed += OnManualJoinPressed;
        manualRow.AddChild(directBtn);
        jv.AddChild(manualRow);

        // Room Waiting View
        _roomView = new CenterContainer { Visible = false };
        bodyMargin.AddChild(_roomView);

        _roomPanel = new PanelContainer { CustomMinimumSize = new Vector2(960f, 540f) };
        _roomPanel.AddThemeStyleboxOverride("panel", ArcadeTheme.MakeGlassPanelStyle(square: false, contentPadX: 16, contentPadY: 16));
        _roomView.AddChild(_roomPanel);

        var rm = new MarginContainer();
        rm.AddThemeConstantOverride("margin_left", 28);
        rm.AddThemeConstantOverride("margin_right", 28);
        rm.AddThemeConstantOverride("margin_top", 22);
        rm.AddThemeConstantOverride("margin_bottom", 22);
        _roomPanel.AddChild(rm);

        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 20);
        rm.AddChild(rv);

        _roomTitleLabel = new Label { Text = "房间", HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(_roomTitleLabel, 32, Colors.White, outlineSize: 5);
        rv.AddChild(_roomTitleLabel);

        _roomMetaLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(_roomMetaLabel, 20, ThemePalette.CounterCyan, outlineSize: 3);
        rv.AddChild(_roomMetaLabel);

        var cardsRow = new HBoxContainer();
        cardsRow.AddThemeConstantOverride("separation", 28);
        cardsRow.SizeFlagsVertical = SizeFlags.ExpandFill;
        rv.AddChild(cardsRow);

        (_hostCardName, _hostCardReady) = AddPlayerSlotCard(cardsRow, "PLAYER 0 · 房主", ThemePalette.GetPieceColor(PieceType.I));
        (_guestCardName, _guestCardReady) = AddPlayerSlotCard(cardsRow, "PLAYER 1 · 客机", ThemePalette.WarnOrange);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 26);
        rv.AddChild(btnRow);

        _readyBtn = ThemePalette.MakeStyledButton("准备就绪", ThemePalette.CounterCyan, 23);
        _readyBtn.CustomMinimumSize = new Vector2(260f, 60f);
        _readyBtn.Pressed += OnReadyPressed;
        btnRow.AddChild(_readyBtn);

        var leaveBtn = ThemePalette.MakeStyledButton("离开房间", ThemePalette.DangerRed, 22);
        leaveBtn.CustomMinimumSize = new Vector2(220f, 60f);
        leaveBtn.Pressed += OnLeaveRoomPressed;
        btnRow.AddChild(leaveBtn);

        // Status Footer
        var footerMargin = new MarginContainer();
        footerMargin.AddThemeConstantOverride("margin_left", 36);
        footerMargin.AddThemeConstantOverride("margin_right", 36);
        footerMargin.AddThemeConstantOverride("margin_bottom", 14);
        root.AddChild(footerMargin);

        _statusLabel = new Label
        {
            Text = "就绪",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 17);
        _statusLabel.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        footerMargin.AddChild(_statusLabel);
    }

    private static LineEdit AddLabeledInput(VBoxContainer parent, string label, string defaultValue)
    {
        var lbl = new Label { Text = label };
        lbl.AddThemeFontSizeOverride("font_size", 18);
        lbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        parent.AddChild(lbl);

        var edit = new LineEdit { Text = defaultValue, CustomMinimumSize = new Vector2(0f, 44f) };
        edit.AddThemeFontSizeOverride("font_size", 18);
        parent.AddChild(edit);
        return edit;
    }

    private static (Label NameLabel, Label ReadyLabel) AddPlayerSlotCard(HBoxContainer parent, string slotTitle, Color accent)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", ThemePalette.MakeFlatPanelStyle(Color.Color8(12, 16, 40, 220), accent, 2, 12));
        parent.AddChild(panel);

        var vb = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vb.AddThemeConstantOverride("separation", 16);
        panel.AddChild(vb);

        var header = new Label { Text = slotTitle, HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(header, 19, accent, outlineSize: 3);
        vb.AddChild(header);

        var nameLbl = new Label { Text = "--", HorizontalAlignment = HorizontalAlignment.Center };
        ArcadeTheme.ApplyArcadeTextStyle(nameLbl, 30, Colors.White, outlineSize: 4);
        vb.AddChild(nameLbl);

        var readyLbl = new Label { Text = "未准备", HorizontalAlignment = HorizontalAlignment.Center };
        readyLbl.AddThemeFontSizeOverride("font_size", 24);
        readyLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        vb.AddChild(readyLbl);

        return (nameLbl, readyLbl);
    }
}
