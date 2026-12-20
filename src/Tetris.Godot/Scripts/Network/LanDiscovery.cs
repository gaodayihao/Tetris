using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Godot;
using Tetris.Core.Protocol;

namespace Tetris.Godot.Network;

public sealed record DiscoveredRoom(
    uint RoomId,
    DiscoveryBeacon Beacon,
    IReadOnlyList<string> CandidateIps,
    double LastSeenTime);

/// <summary>
/// Multi-NIC IPv4 UDP LAN auto-discovery matching docs/specs/network-protocol.md §1 (R3).
/// Broadcasts to all active directed subnet broadcasts + 255.255.255.255 for hotspot & Wi-Fi reliability.
/// Merges beacons from multiple NICs by RoomId and tracks all live candidate IPs.
/// Uses non-blocking socket polling inside _Process to avoid background threads touching Godot nodes.
/// </summary>
public sealed partial class LanDiscovery : Node
{
    public const double BroadcastIntervalSec = 1.0;
    public const double RoomExpireSec = 3.5;

    private sealed class RoomEntry
    {
        public DiscoveryBeacon Beacon;
        public readonly Dictionary<string, double> IpLastSeen = new();
        public double LastSeenTime;

        public DiscoveredRoom ToSnapshot()
        {
            var ips = SortCandidateIps(IpLastSeen.Keys);
            return new DiscoveredRoom(Beacon.RoomId, Beacon, ips, LastSeenTime);
        }
    }

    private readonly Dictionary<uint, RoomEntry> _rooms = new();
    private readonly byte[] _recvBuffer = new byte[512];
    private readonly byte[] _sendBuffer = new byte[ProtocolConstants.MaxBeaconBytes];

    private Socket? _sendSocket;
    private Socket? _recvSocket;
    private DiscoveryBeacon? _hostedBeacon;
    private double _broadcastTimer;
    private double _elapsedTime;

    public IReadOnlyList<DiscoveredRoom> Rooms => GetRoomsSnapshot();
    public event Action? RoomsChanged;

    private List<DiscoveredRoom> GetRoomsSnapshot()
    {
        var list = new List<DiscoveredRoom>(_rooms.Count);
        foreach (var entry in _rooms.Values)
        {
            if (entry.IpLastSeen.Count > 0)
            {
                list.Add(entry.ToSnapshot());
            }
        }

        return list;
    }

    public override void _ExitTree()
    {
        StopHostingBeacon();
        StopListening();
    }

    public override void _Process(double delta)
    {
        _elapsedTime += delta;

        if (_hostedBeacon is not null)
        {
            _broadcastTimer += delta;
            if (_broadcastTimer >= BroadcastIntervalSec)
            {
                _broadcastTimer = 0;
                BroadcastCurrentBeacon();
            }
        }

        if (_recvSocket is not null)
        {
            var changed = PollIncomingPackets();
            changed |= ExpireStaleRooms();
            if (changed)
            {
                RoomsChanged?.Invoke();
            }
        }
    }

    public void StartHostingBeacon(DiscoveryBeacon beacon)
    {
        _hostedBeacon = beacon;
        _broadcastTimer = 0;

        if (_sendSocket is null)
        {
            try
            {
                _sendSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
                {
                    EnableBroadcast = true,
                    Blocking = false,
                };
            }
            catch (Exception ex)
            {
                GD.PushWarning($"LanDiscovery: failed to create broadcast socket: {ex.Message}");
                _sendSocket = null;
                return;
            }
        }

        BroadcastCurrentBeacon();
    }

    public void UpdateBeacon(DiscoveryBeacon beacon)
    {
        _hostedBeacon = beacon;
        if (_sendSocket is not null)
        {
            BroadcastCurrentBeacon();
        }
    }

    public void StopHostingBeacon()
    {
        _hostedBeacon = null;
        _broadcastTimer = 0;
        if (_sendSocket is not null)
        {
            try { _sendSocket.Close(); } catch { }
            _sendSocket.Dispose();
            _sendSocket = null;
        }
    }

    public bool StartListening(out string? error)
    {
        error = null;
        if (_recvSocket is not null)
        {
            return true;
        }

        try
        {
            var sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            sock.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            sock.EnableBroadcast = true;
            sock.Blocking = false;
            sock.Bind(new IPEndPoint(IPAddress.Any, ProtocolConstants.DiscoveryPort));
            _recvSocket = sock;
            return true;
        }
        catch (Exception ex)
        {
            error = $"无法监听 UDP 端口 {ProtocolConstants.DiscoveryPort}: {ex.Message}";
            GD.PushWarning($"LanDiscovery: {error}");
            return false;
        }
    }

    public void StopListening()
    {
        if (_recvSocket is not null)
        {
            try { _recvSocket.Close(); } catch { }
            _recvSocket.Dispose();
            _recvSocket = null;
        }

        if (_rooms.Count > 0)
        {
            _rooms.Clear();
            RoomsChanged?.Invoke();
        }
    }

    public static List<string> GetLocalIPv4Addresses()
    {
        var result = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var uni in ni.GetIPProperties().UnicastAddresses)
                {
                    if (uni.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        var ipStr = uni.Address.ToString();
                        if (!result.Contains(ipStr))
                        {
                            result.Add(ipStr);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"LanDiscovery: failed to enumerate local IPv4: {ex.Message}");
        }

        return result;
    }

    private void BroadcastCurrentBeacon()
    {
        if (_sendSocket is null || _hostedBeacon is null)
        {
            return;
        }

        var beacon = _hostedBeacon.Value;
        if (!DiscoveryBeaconCodec.TryEncode(beacon, _sendBuffer, out var len))
        {
            return;
        }

        var targets = GetBroadcastTargets();
        for (var i = 0; i < targets.Count; i++)
        {
            try
            {
                _sendSocket.SendTo(_sendBuffer, 0, len, SocketFlags.None, new IPEndPoint(targets[i], ProtocolConstants.DiscoveryPort));
            }
            catch (SocketException)
            {
                // Ignore per-interface broadcast errors so remaining NICs still broadcast.
            }
        }
    }

    private static List<IPAddress> GetBroadcastTargets()
    {
        var targets = new List<IPAddress>();
        var seen = new HashSet<uint>();

        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var uni in ni.GetIPProperties().UnicastAddresses)
                {
                    if (uni.Address.AddressFamily != AddressFamily.InterNetwork || uni.IPv4Mask is null)
                    {
                        continue;
                    }

                    var ipBytes = uni.Address.GetAddressBytes();
                    var maskBytes = uni.IPv4Mask.GetAddressBytes();
                    if (ipBytes.Length != 4 || maskBytes.Length != 4)
                    {
                        continue;
                    }

                    var bcastBytes = new byte[4];
                    for (var b = 0; b < 4; b++)
                    {
                        bcastBytes[b] = (byte)(ipBytes[b] | (byte)~maskBytes[b]);
                    }

                    var key = BitConverter.ToUInt32(bcastBytes, 0);
                    if (seen.Add(key))
                    {
                        targets.Add(new IPAddress(bcastBytes));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"LanDiscovery: NIC broadcast enumeration warning: {ex.Message}");
        }

        // Fallback global broadcast for hotspot / Wi-Fi setups
        var globalKey = uint.MaxValue;
        if (seen.Add(globalKey))
        {
            targets.Add(IPAddress.Broadcast);
        }

        return targets;
    }

    private bool PollIncomingPackets()
    {
        var changed = false;
        if (_recvSocket is null)
        {
            return false;
        }

        var maxPackets = 32;
        while (maxPackets-- > 0 && _recvSocket.Available > 0)
        {
            try
            {
                EndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                var read = _recvSocket.ReceiveFrom(_recvBuffer, ref remoteEp);
                if (read <= 0 || remoteEp is not IPEndPoint ipEp)
                {
                    continue;
                }

                if (!DiscoveryBeaconCodec.TryDecode(_recvBuffer.AsSpan(0, read), out var beacon))
                {
                    continue;
                }

                var senderIp = ipEp.Address.ToString();
                if (!_rooms.TryGetValue(beacon.RoomId, out var entry))
                {
                    entry = new RoomEntry { Beacon = beacon, LastSeenTime = _elapsedTime };
                    entry.IpLastSeen[senderIp] = _elapsedTime;
                    _rooms[beacon.RoomId] = entry;
                    changed = true;
                }
                else
                {
                    if (entry.Beacon.PlayerCount != beacon.PlayerCount
                        || entry.Beacon.State != beacon.State
                        || entry.Beacon.RoomName != beacon.RoomName
                        || entry.Beacon.HostName != beacon.HostName
                        || entry.Beacon.GamePort != beacon.GamePort)
                    {
                        changed = true;
                    }

                    if (!entry.IpLastSeen.ContainsKey(senderIp))
                    {
                        changed = true;
                    }

                    entry.Beacon = beacon;
                    entry.IpLastSeen[senderIp] = _elapsedTime;
                    entry.LastSeenTime = _elapsedTime;
                }
            }
            catch (SocketException)
            {
                break;
            }
        }

        return changed;
    }

    private bool ExpireStaleRooms()
    {
        var changed = false;
        List<uint>? expiredRooms = null;

        foreach (var kv in _rooms)
        {
            var entry = kv.Value;
            List<string>? expiredIps = null;
            foreach (var ipKv in entry.IpLastSeen)
            {
                if (_elapsedTime - ipKv.Value > RoomExpireSec)
                {
                    expiredIps ??= new List<string>();
                    expiredIps.Add(ipKv.Key);
                }
            }

            if (expiredIps is not null)
            {
                for (var i = 0; i < expiredIps.Count; i++)
                {
                    entry.IpLastSeen.Remove(expiredIps[i]);
                }

                changed = true;
            }

            if (entry.IpLastSeen.Count == 0)
            {
                expiredRooms ??= new List<uint>();
                expiredRooms.Add(kv.Key);
            }
        }

        if (expiredRooms is not null)
        {
            for (var i = 0; i < expiredRooms.Count; i++)
            {
                _rooms.Remove(expiredRooms[i]);
            }

            changed = true;
        }

        return changed;
    }

    private static List<string> SortCandidateIps(IEnumerable<string> ips)
    {
        var list = new List<string>(ips);
        list.Sort((a, b) =>
        {
            var pa = GetIpPriority(a);
            var pb = GetIpPriority(b);
            var cmp = pa.CompareTo(pb);
            return cmp != 0 ? cmp : string.CompareOrdinal(a, b);
        });
        return list;
    }

    private static int GetIpPriority(string ip)
    {
        if (ip.StartsWith("192.168.", StringComparison.Ordinal)) return 0;
        if (ip.StartsWith("10.", StringComparison.Ordinal)) return 1;
        if (IsPrivate172(ip)) return 2;
        if (ip.StartsWith("169.254.", StringComparison.Ordinal)) return 9;
        if (ip == "127.0.0.1") return 8;
        return 4;
    }

    private static bool IsPrivate172(string ip)
    {
        if (!ip.StartsWith("172.", StringComparison.Ordinal))
        {
            return false;
        }

        var nextDot = ip.IndexOf('.', 4);
        if (nextDot <= 4)
        {
            return false;
        }

        return int.TryParse(ip.AsSpan(4, nextDot - 4), out var second) && second >= 16 && second <= 31;
    }
}
