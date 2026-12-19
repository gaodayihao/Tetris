using System.Buffers.Binary;
using System.Text;

namespace Tetris.Core.Protocol;

/// <summary>
/// Hand-written little-endian codec for UDP LAN discovery beacons matching docs/specs/network-protocol.md §1.2.
/// </summary>
public static class DiscoveryBeaconCodec
{
    private const int FixedHeaderSize = 15; // 4 magic + 1 ver + 4 roomId + 2 port + 1 cnt + 1 max + 1 state + 1 hostLen

    public static bool TryEncode(in DiscoveryBeacon beacon, Span<byte> dest, out int bytesWritten)
    {
        bytesWritten = 0;

        var hostByteCount = Encoding.UTF8.GetByteCount(beacon.HostName ?? string.Empty);
        var roomByteCount = Encoding.UTF8.GetByteCount(beacon.RoomName ?? string.Empty);
        if (hostByteCount > ProtocolConstants.MaxNameBytes || roomByteCount > ProtocolConstants.MaxNameBytes)
        {
            return false;
        }

        var totalSize = FixedHeaderSize + hostByteCount + 1 + roomByteCount;
        if (totalSize > ProtocolConstants.MaxBeaconBytes || dest.Length < totalSize)
        {
            return false;
        }

        ProtocolConstants.BeaconMagic.CopyTo(dest);
        dest[4] = ProtocolConstants.ProtocolVersion;
        BinaryPrimitives.WriteUInt32LittleEndian(dest[5..], beacon.RoomId);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[9..], beacon.GamePort);
        dest[11] = beacon.PlayerCount;
        dest[12] = beacon.MaxPlayers;
        dest[13] = (byte)beacon.State;
        dest[14] = (byte)hostByteCount;

        var offset = 15;
        if (hostByteCount > 0)
        {
            Encoding.UTF8.GetBytes(beacon.HostName!, dest[offset..(offset + hostByteCount)]);
            offset += hostByteCount;
        }

        dest[offset++] = (byte)roomByteCount;
        if (roomByteCount > 0)
        {
            Encoding.UTF8.GetBytes(beacon.RoomName!, dest[offset..(offset + roomByteCount)]);
            offset += roomByteCount;
        }

        bytesWritten = offset;
        return true;
    }

    public static bool TryDecode(ReadOnlySpan<byte> src, out DiscoveryBeacon beacon)
    {
        beacon = default;

        if (src.Length < FixedHeaderSize + 1 || src.Length > ProtocolConstants.MaxBeaconBytes)
        {
            return false;
        }

        if (!src[..4].SequenceEqual(ProtocolConstants.BeaconMagic))
        {
            return false;
        }

        if (src[4] != ProtocolConstants.ProtocolVersion)
        {
            return false;
        }

        var roomId = BinaryPrimitives.ReadUInt32LittleEndian(src[5..]);
        var gamePort = BinaryPrimitives.ReadUInt16LittleEndian(src[9..]);
        var playerCount = src[11];
        var maxPlayers = src[12];
        var rawState = src[13];
        if (rawState > (byte)RoomState.Result)
        {
            return false;
        }

        var hostLen = src[14];
        if (hostLen > ProtocolConstants.MaxNameBytes)
        {
            return false;
        }

        var offset = 15;
        if (src.Length < offset + hostLen + 1)
        {
            return false;
        }

        var hostName = hostLen == 0 ? string.Empty : Encoding.UTF8.GetString(src[offset..(offset + hostLen)]);
        offset += hostLen;

        var roomLen = src[offset++];
        if (roomLen > ProtocolConstants.MaxNameBytes || src.Length != offset + roomLen)
        {
            return false;
        }

        var roomName = roomLen == 0 ? string.Empty : Encoding.UTF8.GetString(src[offset..(offset + roomLen)]);

        beacon = new DiscoveryBeacon(roomId, gamePort, playerCount, maxPlayers, (RoomState)rawState, hostName, roomName);
        return true;
    }
}
