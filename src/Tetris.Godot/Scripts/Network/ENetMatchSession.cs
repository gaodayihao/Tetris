using System.Text;
using Godot;
using Tetris.Core.Protocol;
using Tetris.Godot.Persistence;

namespace Tetris.Godot.Network;

public enum SessionPhase
{
    Disconnected,
    Connecting,
    Lobby,
    Countdown,
    Playing,
    RoundResult,
    SeriesResult,
}

/// <summary>
/// Low-level ENet 1v1 session and room state machine matching docs/specs/network-protocol.md §2–§3.
/// Zero reflection, zero [Rpc], uses hand-written NetProtocolCodec.
/// Mounted under SceneTree.Root via GameSessionArgs so it survives Lobby -> VersusMatch transitions.
/// </summary>
public sealed partial class ENetMatchSession : Node
{
    private const int ReliableChannel = 0;
    private const int SnapshotChannel = 1;
    private const int MaxChannels = 2;
    private const double HeartbeatIntervalSec = 1.0;
    private const double DisconnectTimeoutSec = 5.0;
    private const ushort DefaultCountdownMs = 3000;

    private readonly byte[] _txBuffer = new byte[256];
    private readonly List<ENetPacketPeer> _pendingConnectPeers = new();

    private ENetConnection? _enet;
    private ENetPacketPeer? _remotePeer;
    private double _elapsedSec;
    private double _pingTimer;
    private double _lastRecvTime;
    private uint _attackSeq;
    private uint _matchIdCounter;
    private bool _hostPendingLocalTopOut;
    private PlayerTopOutMessage _localTopOutMsg;
    private bool _roundResolved;

    public bool IsHost { get; private set; }
    public byte LocalPlayerId => IsHost ? (byte)0 : (byte)1;
    public string LocalPlayerName { get; private set; } = "Player";
    public string RemotePlayerName { get; private set; } = string.Empty;
    public string RoomName { get; private set; } = string.Empty;
    public uint RoomId { get; private set; }
    public int GamePort { get; private set; } = ProtocolConstants.GamePort;
    public SessionPhase Phase { get; private set; } = SessionPhase.Disconnected;
    public bool HasRemotePeer => _remotePeer is not null && Phase != SessionPhase.Disconnected && Phase != SessionPhase.Connecting;

    public bool LocalReady { get; private set; }
    public bool RemoteReady { get; private set; }
    public bool LocalContinue { get; private set; }
    public bool RemoteContinue { get; private set; }
    public int PingMs { get; private set; }

    // Configurable room rules (host authoritative)
    public ushort ComboTimeoutMs { get; set; } = 2000;
    public byte TotalRounds { get; set; } = 5;
    public bool UseSameSeed { get; set; } = true;

    // Multi-round series tracking (R16)
    public uint CurrentMatchId { get; private set; }
    public byte CurrentRound { get; private set; } = 1;
    public byte Wins0 { get; private set; }
    public byte Wins1 { get; private set; }
    public uint SeriesScore0 { get; private set; }
    public uint SeriesScore1 { get; private set; }
    public ushort SeriesLines0 { get; private set; }
    public ushort SeriesLines1 { get; private set; }
    public MatchStartMessage LatestMatchStart { get; private set; }
    public MatchResultMessage LatestMatchResult { get; private set; }

    public event Action? LobbyStateChanged;
    public event Action<MatchStartMessage>? MatchStarted;
    public event Action<BoardSnapshotMessage>? OpponentSnapshotReceived;
    public event Action<GarbageAttackMessage>? GarbageAttackReceived;
    public event Action<MatchResultMessage>? MatchResultReceived;
    public event Action? ContinueStateChanged;
    public event Action<string>? Disconnected;

    public override void _ExitTree()
    {
        CloseSession();
    }

    public DiscoveryBeacon BuildCurrentBeacon()
    {
        var state = Phase switch
        {
            SessionPhase.Countdown => RoomState.Countdown,
            SessionPhase.Playing => RoomState.Playing,
            SessionPhase.RoundResult or SessionPhase.SeriesResult => RoomState.Result,
            _ => RoomState.Lobby,
        };

        return new DiscoveryBeacon(
            RoomId,
            (ushort)GamePort,
            (byte)(HasRemotePeer ? 2 : 1),
            2,
            state,
            TruncateUtf8(LocalPlayerName, ProtocolConstants.MaxNameBytes),
            TruncateUtf8(RoomName, ProtocolConstants.MaxNameBytes));
    }

    public bool StartHost(
        string playerName,
        string roomName,
        int port,
        ushort comboTimeoutMs,
        byte totalRounds,
        out string? error,
        bool useSameSeed = true)
    {
        CloseSession();
        error = null;

        LocalPlayerName = TruncateUtf8(string.IsNullOrWhiteSpace(playerName) ? "房主" : playerName.Trim(), ProtocolConstants.MaxNameBytes);
        RoomName = TruncateUtf8(string.IsNullOrWhiteSpace(roomName) ? $"{LocalPlayerName}的房间" : roomName.Trim(), ProtocolConstants.MaxNameBytes);
        GamePort = Math.Clamp(port, 1024, 65535);
        ComboTimeoutMs = comboTimeoutMs;
        TotalRounds = totalRounds is 1 or 5 or 10 or 15 or 20 ? totalRounds : (byte)5;
        UseSameSeed = useSameSeed;
        RoomId = SeedHelper.CreateSeed();
        _matchIdCounter = 0;
        ResetSeriesCounters();

        var enet = new ENetConnection();
        var err = enet.CreateHostBound("0.0.0.0", GamePort, maxPeers: 4, maxChannels: MaxChannels);
        if (err != Error.Ok)
        {
            error = $"无法绑定 ENet 端口 {GamePort} ({err})";
            return false;
        }

        _enet = enet;
        IsHost = true;
        Phase = SessionPhase.Lobby;
        LocalReady = false;
        RemoteReady = false;
        RemotePlayerName = string.Empty;
        _lastRecvTime = _elapsedSec;
        LobbyStateChanged?.Invoke();
        return true;
    }

    public bool ConnectToHost(string hostIp, int port, string playerName, out string? error)
        => ConnectToHostCandidates([hostIp], port, playerName, out error);

    public bool ConnectToHostCandidates(IReadOnlyList<string> candidateIps, int port, string playerName, out string? error)
    {
        CloseSession();
        error = null;

        var uniqueIps = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (candidateIps is not null)
        {
            for (var i = 0; i < candidateIps.Count; i++)
            {
                var ip = candidateIps[i]?.Trim();
                if (!string.IsNullOrWhiteSpace(ip) && seen.Add(ip))
                {
                    uniqueIps.Add(ip);
                }
            }
        }

        if (uniqueIps.Count == 0)
        {
            error = "请输入房主 IP 地址";
            return false;
        }

        LocalPlayerName = TruncateUtf8(string.IsNullOrWhiteSpace(playerName) ? "客机" : playerName.Trim(), ProtocolConstants.MaxNameBytes);
        GamePort = Math.Clamp(port, 1024, 65535);
        ResetSeriesCounters();

        var enet = new ENetConnection();
        var err = enet.CreateHost(maxPeers: Math.Max(4, uniqueIps.Count + 1), maxChannels: MaxChannels);
        if (err != Error.Ok)
        {
            error = $"无法创建 ENet 客户端 ({err})";
            return false;
        }

        _pendingConnectPeers.Clear();
        for (var i = 0; i < uniqueIps.Count; i++)
        {
            try
            {
                var peer = enet.ConnectToHost(uniqueIps[i], GamePort, MaxChannels);
                if (peer is not null)
                {
                    _pendingConnectPeers.Add(peer);
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"ENetMatchSession: candidate connect failed ({uniqueIps[i]}:{GamePort}): {ex.Message}");
            }
        }

        if (_pendingConnectPeers.Count == 0)
        {
            enet.Destroy();
            error = $"连接 {string.Join(", ", uniqueIps)}:{GamePort} 失败";
            return false;
        }

        _enet = enet;
        _remotePeer = null;
        IsHost = false;
        Phase = SessionPhase.Connecting;
        LocalReady = false;
        RemoteReady = false;
        RemotePlayerName = string.Empty;
        _lastRecvTime = _elapsedSec;
        _pingTimer = 0;
        return true;
    }

    public void CloseSession()
    {
        for (var i = 0; i < _pendingConnectPeers.Count; i++)
        {
            var p = _pendingConnectPeers[i];
            if (p != _remotePeer)
            {
                try { p.PeerDisconnectNow(); } catch { }
            }
        }

        _pendingConnectPeers.Clear();

        if (_remotePeer is not null)
        {
            try { _remotePeer.PeerDisconnectNow(); } catch { }
            _remotePeer = null;
        }

        if (_enet is not null)
        {
            try { _enet.Flush(); } catch { }
            try { _enet.Destroy(); } catch { }
            _enet = null;
        }

        Phase = SessionPhase.Disconnected;
        HasResetFlags();
    }

    private void HasResetFlags()
    {
        LocalReady = false;
        RemoteReady = false;
        LocalContinue = false;
        RemoteContinue = false;
        RemotePlayerName = string.Empty;
        PingMs = 0;
        _hostPendingLocalTopOut = false;
        _roundResolved = false;
    }

    public void SetLocalReady(bool ready)
    {
        LocalReady = ready;
        SendReadyState(LocalPlayerId, ready);
        LobbyStateChanged?.Invoke();

        if (IsHost && Phase == SessionPhase.Lobby && HasRemotePeer && LocalReady && RemoteReady)
        {
            ResetSeriesCounters();
            StartNextRoundFromHost(roundNumber: 1);
        }
    }

    public void MarkPlayingStarted()
    {
        if (Phase == SessionPhase.Countdown)
        {
            Phase = SessionPhase.Playing;
        }
    }

    public void SendBoardSnapshot(in BoardSnapshotMessage msg)
    {
        if (!HasRemotePeer || _remotePeer is null || _enet is null)
        {
            return;
        }

        if (NetProtocolCodec.TryEncodeBoardSnapshot(LocalPlayerId, msg, _txBuffer, out var len))
        {
            SendRaw(SnapshotChannel, len, reliable: false);
        }
    }

    public void SendGarbageAttack(int lines, int holeCol, AttackReasonCode reason)
    {
        if (!HasRemotePeer || lines <= 0)
        {
            return;
        }

        var targetId = IsHost ? (byte)1 : (byte)0;
        var msg = new GarbageAttackMessage(
            CurrentMatchId,
            ++_attackSeq,
            targetId,
            (byte)Math.Clamp(lines, 1, 255),
            (byte)Math.Clamp(holeCol, 0, 9),
            reason);

        if (NetProtocolCodec.TryEncodeGarbageAttack(LocalPlayerId, msg, _txBuffer, out var len))
        {
            SendRaw(ReliableChannel, len, reliable: true);
        }
    }

    public void NotifyLocalTopOut(int finalScore, int finalLines, int elapsedMs)
    {
        if (_roundResolved)
        {
            return;
        }

        var msg = new PlayerTopOutMessage(
            CurrentMatchId,
            LocalPlayerId,
            (uint)Math.Max(0, finalScore),
            (ushort)Math.Clamp(finalLines, 0, ushort.MaxValue),
            (uint)Math.Max(0, elapsedMs));

        if (IsHost)
        {
            _hostPendingLocalTopOut = true;
            _localTopOutMsg = msg;
            // Authoritative host immediately awards round win to opponent (or wait if simultaneous packet in flight)
            ResolveRoundAsHost(winnerId: 1, MatchResultReason.TopOut, msg.FinalScore, msg.FinalLines, _lastOpponentScore, _lastOpponentLines);
        }
        else if (NetProtocolCodec.TryEncodePlayerTopOut(LocalPlayerId, msg, _txBuffer, out var len))
        {
            SendRaw(ReliableChannel, len, reliable: true);
        }
    }

    private uint _lastOpponentScore;
    private ushort _lastOpponentLines;

    public void RequestContinueOrRematch()
    {
        if (Phase != SessionPhase.RoundResult && Phase != SessionPhase.SeriesResult)
        {
            return;
        }

        LocalContinue = true;
        var msg = new RematchRequestMessage(CurrentMatchId, LocalPlayerId, true);
        if (NetProtocolCodec.TryEncodeRematchRequest(LocalPlayerId, msg, _txBuffer, out var len))
        {
            SendRaw(ReliableChannel, len, reliable: true);
        }

        ContinueStateChanged?.Invoke();
        TryAdvanceAfterContinue();
    }

    public void ReturnToLobby()
    {
        LocalContinue = false;
        RemoteContinue = false;
        LocalReady = false;
        RemoteReady = false;
        _roundResolved = false;

        if (HasRemotePeer)
        {
            var cancel = new RematchRequestMessage(CurrentMatchId, LocalPlayerId, false);
            if (NetProtocolCodec.TryEncodeRematchRequest(LocalPlayerId, cancel, _txBuffer, out var len))
            {
                SendRaw(ReliableChannel, len, reliable: true);
            }

            Phase = SessionPhase.Lobby;
            LobbyStateChanged?.Invoke();
        }
        else if (IsHost && _enet is not null)
        {
            Phase = SessionPhase.Lobby;
            LobbyStateChanged?.Invoke();
        }
    }

    public override void _Process(double delta)
    {
        _elapsedSec += delta;
        if (_enet is null)
        {
            return;
        }

        // Poll all pending ENet events
        var maxEvents = 64;
        while (maxEvents-- > 0 && _enet is not null)
        {
            var ev = _enet.Service(0);
            if (ev.Count == 0)
            {
                break;
            }

            var eventType = (ENetConnection.EventType)(int)ev[0];
            if (eventType == ENetConnection.EventType.None)
            {
                break;
            }

            var peer = ev[1].As<ENetPacketPeer>();
            switch (eventType)
            {
                case ENetConnection.EventType.Connect:
                    HandlePeerConnect(peer);
                    break;
                case ENetConnection.EventType.Disconnect:
                    HandlePeerDisconnect(peer, "对端已断开连接");
                    break;
                case ENetConnection.EventType.Receive:
                    HandlePeerReceive(peer);
                    break;
            }
        }

        if (_enet is null)
        {
            return;
        }

        // Heartbeat & timeout monitoring
        if (HasRemotePeer)
        {
            _pingTimer += delta;
            if (_pingTimer >= HeartbeatIntervalSec)
            {
                _pingTimer = 0;
                var ping = new PingMessage((uint)(_elapsedSec * 1000.0));
                if (NetProtocolCodec.TryEncodePing(LocalPlayerId, ping, _txBuffer, out var len))
                {
                    SendRaw(ReliableChannel, len, reliable: true);
                }
            }

            if (_elapsedSec - _lastRecvTime > DisconnectTimeoutSec)
            {
                HandlePeerDisconnect(_remotePeer!, "连接超时 (5秒未收到响应)");
            }
        }
        else if (Phase == SessionPhase.Connecting && _elapsedSec - _lastRecvTime > DisconnectTimeoutSec)
        {
            CloseSession();
            Disconnected?.Invoke("连接房主超时，请检查 IP/热点网络");
        }
    }

    private void HandlePeerConnect(ENetPacketPeer peer)
    {
        _lastRecvTime = _elapsedSec;
        _pingTimer = 0;

        if (IsHost)
        {
            if (_remotePeer is not null && _remotePeer != peer)
            {
                SendWelcomeTo(peer, assignedId: 255, RejectReason.Full);
                peer.PeerDisconnectLater();
                return;
            }

            if (Phase != SessionPhase.Lobby)
            {
                SendWelcomeTo(peer, assignedId: 255, RejectReason.InMatch);
                peer.PeerDisconnectLater();
                return;
            }

            _remotePeer = peer;
            RemoteReady = false;
            LocalReady = false;
        }
        else
        {
            // Client race: pick the first candidate NIC peer that completes connection, drop all others.
            if (_remotePeer is not null)
            {
                if (peer != _remotePeer)
                {
                    try { peer.PeerDisconnectNow(); } catch { }
                }

                return;
            }

            _remotePeer = peer;
            for (var i = 0; i < _pendingConnectPeers.Count; i++)
            {
                var pending = _pendingConnectPeers[i];
                if (pending != peer)
                {
                    try { pending.PeerDisconnectNow(); } catch { }
                }
            }

            _pendingConnectPeers.Clear();

            var hello = new HelloMessage(ProtocolConstants.ProtocolVersion, LocalPlayerName);
            if (NetProtocolCodec.TryEncodeHello(LocalPlayerId, hello, _txBuffer, out var len))
            {
                SendRaw(ReliableChannel, len, reliable: true);
            }
        }
    }

    private void HandlePeerDisconnect(ENetPacketPeer? peer, string reason)
    {
        if (!IsHost && Phase == SessionPhase.Connecting && _remotePeer is null)
        {
            if (peer is not null)
            {
                _pendingConnectPeers.Remove(peer);
            }

            if (_pendingConnectPeers.Count > 0)
            {
                return;
            }

            CloseSession();
            Disconnected?.Invoke("无法连接到房主任何网卡，请检查网络或手动输入 IP");
            return;
        }

        if (peer is not null && _remotePeer is not null && peer != _remotePeer)
        {
            return;
        }

        _remotePeer = null;

        if (Phase == SessionPhase.Countdown || Phase == SessionPhase.Playing)
        {
            var winner = LocalPlayerId;
            var res = new MatchResultMessage(
                CurrentMatchId,
                winner,
                MatchResultReason.Disconnect,
                IsHost ? _lastLocalScoreSnapshot : _lastOpponentScore,
                IsHost ? _lastOpponentScore : _lastLocalScoreSnapshot,
                IsHost ? _lastLocalLinesSnapshot : _lastOpponentLines,
                IsHost ? _lastOpponentLines : _lastLocalLinesSnapshot,
                CurrentRound,
                TotalRounds,
                Wins0,
                Wins1,
                IsSeriesFinal: true);
            LatestMatchResult = res;
            Phase = SessionPhase.SeriesResult;
            MatchResultReceived?.Invoke(res);
            return;
        }

        if (IsHost)
        {
            RemotePlayerName = string.Empty;
            RemoteReady = false;
            LocalReady = false;
            RemoteContinue = false;
            LocalContinue = false;
            Phase = SessionPhase.Lobby;
            LobbyStateChanged?.Invoke();
        }
        else
        {
            CloseSession();
            Disconnected?.Invoke(reason);
        }
    }

    private uint _lastLocalScoreSnapshot;
    private ushort _lastLocalLinesSnapshot;

    public void UpdateLocalScoreCache(int score, int lines)
    {
        _lastLocalScoreSnapshot = (uint)Math.Max(0, score);
        _lastLocalLinesSnapshot = (ushort)Math.Clamp(lines, 0, ushort.MaxValue);
    }

    private void HandlePeerReceive(ENetPacketPeer peer)
    {
        while (peer.GetAvailablePacketCount() > 0)
        {
            var packet = peer.GetPacket();
            if (packet is null || packet.Length == 0)
            {
                continue;
            }

            _lastRecvTime = _elapsedSec;
            var span = packet.AsSpan();
            if (!NetProtocolCodec.TryReadHeader(span, out var msgType, out _))
            {
                continue;
            }

            switch (msgType)
            {
                case MessageType.Hello:
                    if (IsHost && NetProtocolCodec.TryDecodeHello(span, out _, out var hello))
                    {
                        if (hello.ProtocolVersion != ProtocolConstants.ProtocolVersion)
                        {
                            SendWelcomeTo(peer, 255, RejectReason.VersionMismatch);
                            peer.PeerDisconnectLater();
                        }
                        else
                        {
                            RemotePlayerName = string.IsNullOrWhiteSpace(hello.PlayerName) ? "客机" : hello.PlayerName;
                            SendWelcomeTo(peer, assignedId: 1, RejectReason.Ok);
                            SendReadyState(0, LocalReady);
                            LobbyStateChanged?.Invoke();
                        }
                    }

                    break;

                case MessageType.Welcome:
                    if (!IsHost && NetProtocolCodec.TryDecodeWelcome(span, out _, out var welcome))
                    {
                        if (welcome.RejectReason != RejectReason.Ok)
                        {
                            var msg = welcome.RejectReason switch
                            {
                                RejectReason.Full => "房间已满",
                                RejectReason.VersionMismatch => "协议版本不匹配",
                                RejectReason.InMatch => "房间正在对战中",
                                _ => "房主拒绝连接",
                            };
                            CloseSession();
                            Disconnected?.Invoke(msg);
                        }
                        else
                        {
                            RemotePlayerName = string.IsNullOrWhiteSpace(welcome.HostName) ? "房主" : welcome.HostName;
                            Phase = SessionPhase.Lobby;
                            LobbyStateChanged?.Invoke();
                        }
                    }

                    break;

                case MessageType.ReadyState:
                    if (NetProtocolCodec.TryDecodeReadyState(span, out _, out var rs))
                    {
                        RemoteReady = rs.IsReady;
                        LobbyStateChanged?.Invoke();
                        if (IsHost && Phase == SessionPhase.Lobby && HasRemotePeer && LocalReady && RemoteReady)
                        {
                            ResetSeriesCounters();
                            StartNextRoundFromHost(roundNumber: 1);
                        }
                    }

                    break;

                case MessageType.MatchStart:
                    if (!IsHost && NetProtocolCodec.TryDecodeMatchStart(span, out _, out var start))
                    {
                        ApplyMatchStart(start);
                    }

                    break;

                case MessageType.BoardSnapshot:
                    if (NetProtocolCodec.TryDecodeBoardSnapshot(span, out _, out var snap))
                    {
                        _lastOpponentScore = snap.Score;
                        _lastOpponentLines = snap.Lines;
                        OpponentSnapshotReceived?.Invoke(snap);
                    }

                    break;

                case MessageType.GarbageAttack:
                    if (NetProtocolCodec.TryDecodeGarbageAttack(span, out _, out var atk))
                    {
                        if (atk.MatchId == CurrentMatchId && Phase == SessionPhase.Playing)
                        {
                            GarbageAttackReceived?.Invoke(atk);
                        }
                    }

                    break;

                case MessageType.PlayerTopOut:
                    if (IsHost && NetProtocolCodec.TryDecodePlayerTopOut(span, out _, out var topOut))
                    {
                        if (topOut.MatchId == CurrentMatchId && !_roundResolved)
                        {
                            if (_hostPendingLocalTopOut)
                            {
                                ResolveRoundAsHost(MatchResultMessage.DrawWinnerId, MatchResultReason.TopOut, _localTopOutMsg.FinalScore, _localTopOutMsg.FinalLines, topOut.FinalScore, topOut.FinalLines);
                            }
                            else
                            {
                                ResolveRoundAsHost(winnerId: 0, MatchResultReason.TopOut, _lastLocalScoreSnapshot, _lastLocalLinesSnapshot, topOut.FinalScore, topOut.FinalLines);
                            }
                        }
                    }

                    break;

                case MessageType.MatchResult:
                    if (!IsHost && NetProtocolCodec.TryDecodeMatchResult(span, out _, out var result))
                    {
                        ApplyMatchResult(result);
                    }

                    break;

                case MessageType.RematchRequest:
                    if (NetProtocolCodec.TryDecodeRematchRequest(span, out _, out var req))
                    {
                        if (!req.WantRematch)
                        {
                            RemoteContinue = false;
                            LocalContinue = false;
                            LocalReady = false;
                            RemoteReady = false;
                            Phase = SessionPhase.Lobby;
                            LobbyStateChanged?.Invoke();
                        }
                        else if (req.MatchId == CurrentMatchId)
                        {
                            RemoteContinue = true;
                            ContinueStateChanged?.Invoke();
                            TryAdvanceAfterContinue();
                        }
                    }

                    break;

                case MessageType.Ping:
                    if (NetProtocolCodec.TryDecodePing(span, out _, out var ping))
                    {
                        var pong = new PongMessage(ping.TimestampMs);
                        if (NetProtocolCodec.TryEncodePong(LocalPlayerId, pong, _txBuffer, out var len))
                        {
                            SendRaw(ReliableChannel, len, reliable: true);
                        }
                    }

                    break;

                case MessageType.Pong:
                    if (NetProtocolCodec.TryDecodePong(span, out _, out var pongMsg))
                    {
                        var nowMs = (uint)(_elapsedSec * 1000.0);
                        if (nowMs >= pongMsg.EchoTimestampMs)
                        {
                            PingMs = (int)Math.Min(999, nowMs - pongMsg.EchoTimestampMs);
                        }
                    }

                    break;
            }
        }
    }

    private void StartNextRoundFromHost(byte roundNumber)
    {
        _matchIdCounter++;
        var seed0 = SeedHelper.CreateSeed();
        var seed1 = UseSameSeed ? seed0 : SeedHelper.CreateSeed();
        var start = new MatchStartMessage(
            _matchIdCounter,
            seed0,
            seed1,
            DefaultCountdownMs,
            ComboTimeoutMs,
            roundNumber,
            TotalRounds);

        if (NetProtocolCodec.TryEncodeMatchStart(LocalPlayerId, start, _txBuffer, out var len))
        {
            SendRaw(ReliableChannel, len, reliable: true);
        }

        ApplyMatchStart(start);
    }

    private void ApplyMatchStart(in MatchStartMessage start)
    {
        CurrentMatchId = start.MatchId;
        CurrentRound = start.CurrentRound;
        TotalRounds = start.TotalRounds;
        ComboTimeoutMs = start.ComboTimeoutMs;
        LatestMatchStart = start;

        if (start.CurrentRound == 1)
        {
            Wins0 = 0;
            Wins1 = 0;
            SeriesScore0 = 0;
            SeriesScore1 = 0;
            SeriesLines0 = 0;
            SeriesLines1 = 0;
        }

        LocalReady = false;
        RemoteReady = false;
        LocalContinue = false;
        RemoteContinue = false;
        _hostPendingLocalTopOut = false;
        _roundResolved = false;
        _lastOpponentScore = 0;
        _lastOpponentLines = 0;
        _lastLocalScoreSnapshot = 0;
        _lastLocalLinesSnapshot = 0;

        Phase = SessionPhase.Countdown;
        MatchStarted?.Invoke(start);
    }

    private void ResolveRoundAsHost(
        byte winnerId,
        MatchResultReason reason,
        uint score0,
        ushort lines0,
        uint score1,
        ushort lines1)
    {
        if (_roundResolved)
        {
            return;
        }

        _roundResolved = true;
        if (winnerId == 0) Wins0++;
        else if (winnerId == 1) Wins1++;

        var isFinal = CurrentRound >= TotalRounds || reason == MatchResultReason.Disconnect;
        var res = new MatchResultMessage(
            CurrentMatchId,
            winnerId,
            reason,
            score0,
            score1,
            lines0,
            lines1,
            CurrentRound,
            TotalRounds,
            Wins0,
            Wins1,
            isFinal);

        if (NetProtocolCodec.TryEncodeMatchResult(LocalPlayerId, res, _txBuffer, out var len))
        {
            SendRaw(ReliableChannel, len, reliable: true);
        }

        ApplyMatchResult(res);
    }

    private void ApplyMatchResult(in MatchResultMessage res)
    {
        _roundResolved = true;
        LatestMatchResult = res;
        CurrentRound = res.CurrentRound;
        TotalRounds = res.TotalRounds;
        Wins0 = res.Wins0;
        Wins1 = res.Wins1;
        SeriesScore0 += res.Score0;
        SeriesScore1 += res.Score1;
        SeriesLines0 = (ushort)Math.Min(ushort.MaxValue, SeriesLines0 + res.Lines0);
        SeriesLines1 = (ushort)Math.Min(ushort.MaxValue, SeriesLines1 + res.Lines1);

        LocalContinue = false;
        RemoteContinue = false;
        Phase = res.IsSeriesFinal ? SessionPhase.SeriesResult : SessionPhase.RoundResult;
        MatchResultReceived?.Invoke(res);
    }

    private void TryAdvanceAfterContinue()
    {
        if (!IsHost || !LocalContinue || !RemoteContinue)
        {
            return;
        }

        if (Phase == SessionPhase.RoundResult && CurrentRound < TotalRounds)
        {
            StartNextRoundFromHost((byte)(CurrentRound + 1));
        }
        else if (Phase == SessionPhase.SeriesResult)
        {
            ResetSeriesCounters();
            StartNextRoundFromHost(1);
        }
    }

    private void ResetSeriesCounters()
    {
        CurrentRound = 1;
        Wins0 = 0;
        Wins1 = 0;
        SeriesScore0 = 0;
        SeriesScore1 = 0;
        SeriesLines0 = 0;
        SeriesLines1 = 0;
        LocalContinue = false;
        RemoteContinue = false;
        _roundResolved = false;
    }

    private void SendReadyState(byte playerId, bool ready)
    {
        if (!HasRemotePeer)
        {
            return;
        }

        var msg = new ReadyStateMessage(playerId, ready);
        if (NetProtocolCodec.TryEncodeReadyState(LocalPlayerId, msg, _txBuffer, out var len))
        {
            SendRaw(ReliableChannel, len, reliable: true);
        }
    }

    private void SendWelcomeTo(ENetPacketPeer peer, byte assignedId, RejectReason reason)
    {
        var msg = new WelcomeMessage(assignedId, reason, LocalPlayerName);
        if (NetProtocolCodec.TryEncodeWelcome(0, msg, _txBuffer, out var len))
        {
            var data = _txBuffer.AsSpan(0, len).ToArray();
            peer.Send(ReliableChannel, data, (int)ENetPacketPeer.FlagReliable);
            _enet?.Flush();
        }
    }

    private void SendRaw(int channel, int len, bool reliable)
    {
        if (_remotePeer is null || _enet is null)
        {
            return;
        }

        var data = _txBuffer.AsSpan(0, len).ToArray();
        var flags = reliable ? (int)ENetPacketPeer.FlagReliable : 0;
        _remotePeer.Send(channel, data, flags);
        _enet.Flush();
    }

    private static string TruncateUtf8(string input, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(input) <= maxBytes)
        {
            return input;
        }

        var len = input.Length;
        while (len > 0 && Encoding.UTF8.GetByteCount(input.AsSpan(0, len)) > maxBytes)
        {
            len--;
        }

        return input[..len];
    }
}
