using System.Buffers.Binary;
using System.Text;
using Tetris.Core.Model;

namespace Tetris.Core.Protocol;

/// <summary>
/// Hand-written little-endian ENet message codec matching docs/specs/network-protocol.md §2.
/// </summary>
public static class NetProtocolCodec
{
    public const int HeaderSize = 2;

    public static bool TryReadHeader(ReadOnlySpan<byte> src, out MessageType msgType, out byte senderPlayerId)
    {
        msgType = default;
        senderPlayerId = 0;

        if (src.Length < HeaderSize)
        {
            return false;
        }

        var raw = src[0];
        if (raw < (byte)MessageType.Hello || raw > (byte)MessageType.Pong)
        {
            return false;
        }

        msgType = (MessageType)raw;
        senderPlayerId = src[1];
        return true;
    }

    public static bool TryEncodeHello(byte senderId, in HelloMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        var nameBytes = Encoding.UTF8.GetByteCount(msg.PlayerName ?? string.Empty);
        if (nameBytes > ProtocolConstants.MaxNameBytes)
        {
            return false;
        }

        var total = HeaderSize + 2 + nameBytes;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.Hello, senderId);
        dest[2] = msg.ProtocolVersion;
        dest[3] = (byte)nameBytes;
        if (nameBytes > 0)
        {
            Encoding.UTF8.GetBytes(msg.PlayerName!, dest[4..(4 + nameBytes)]);
        }

        written = total;
        return true;
    }

    public static bool TryDecodeHello(ReadOnlySpan<byte> src, out byte senderId, out HelloMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.Hello, out senderId) || src.Length < HeaderSize + 2)
        {
            return false;
        }

        var ver = src[2];
        var nameLen = src[3];
        if (nameLen > ProtocolConstants.MaxNameBytes || src.Length != HeaderSize + 2 + nameLen)
        {
            return false;
        }

        var name = nameLen == 0 ? string.Empty : Encoding.UTF8.GetString(src[4..(4 + nameLen)]);
        msg = new HelloMessage(ver, name);
        return true;
    }

    public static bool TryEncodeWelcome(byte senderId, in WelcomeMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        var nameBytes = Encoding.UTF8.GetByteCount(msg.HostName ?? string.Empty);
        if (nameBytes > ProtocolConstants.MaxNameBytes)
        {
            return false;
        }

        var total = HeaderSize + 3 + nameBytes;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.Welcome, senderId);
        dest[2] = msg.AssignedPlayerId;
        dest[3] = (byte)msg.RejectReason;
        dest[4] = (byte)nameBytes;
        if (nameBytes > 0)
        {
            Encoding.UTF8.GetBytes(msg.HostName!, dest[5..(5 + nameBytes)]);
        }

        written = total;
        return true;
    }

    public static bool TryDecodeWelcome(ReadOnlySpan<byte> src, out byte senderId, out WelcomeMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.Welcome, out senderId) || src.Length < HeaderSize + 3)
        {
            return false;
        }

        var assigned = src[2];
        var reasonRaw = src[3];
        if (reasonRaw > (byte)RejectReason.InMatch)
        {
            return false;
        }

        var nameLen = src[4];
        if (nameLen > ProtocolConstants.MaxNameBytes || src.Length != HeaderSize + 3 + nameLen)
        {
            return false;
        }

        var name = nameLen == 0 ? string.Empty : Encoding.UTF8.GetString(src[5..(5 + nameLen)]);
        msg = new WelcomeMessage(assigned, (RejectReason)reasonRaw, name);
        return true;
    }

    public static bool TryEncodeReadyState(byte senderId, in ReadyStateMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 2;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.ReadyState, senderId);
        dest[2] = msg.PlayerId;
        dest[3] = msg.IsReady ? (byte)1 : (byte)0;
        written = total;
        return true;
    }

    public static bool TryDecodeReadyState(ReadOnlySpan<byte> src, out byte senderId, out ReadyStateMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.ReadyState, out senderId) || src.Length != HeaderSize + 2)
        {
            return false;
        }

        msg = new ReadyStateMessage(src[2], src[3] != 0);
        return true;
    }

    public static bool TryEncodeMatchStart(byte senderId, in MatchStartMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 18;
        if (dest.Length < total || msg.CurrentRound == 0 || msg.TotalRounds == 0 || msg.CurrentRound > msg.TotalRounds)
        {
            return false;
        }

        WriteHeader(dest, MessageType.MatchStart, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.MatchId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[6..], msg.SeedPlayer0);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[10..], msg.SeedPlayer1);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[14..], msg.CountdownMs);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[16..], msg.ComboTimeoutMs);
        dest[18] = msg.CurrentRound;
        dest[19] = msg.TotalRounds;
        written = total;
        return true;
    }

    public static bool TryDecodeMatchStart(ReadOnlySpan<byte> src, out byte senderId, out MatchStartMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.MatchStart, out senderId) || src.Length != HeaderSize + 18)
        {
            return false;
        }

        var currentRound = src[18];
        var totalRounds = src[19];
        if (currentRound == 0 || totalRounds == 0 || currentRound > totalRounds)
        {
            return false;
        }

        msg = new MatchStartMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(src[2..]),
            BinaryPrimitives.ReadUInt32LittleEndian(src[6..]),
            BinaryPrimitives.ReadUInt32LittleEndian(src[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(src[14..]),
            BinaryPrimitives.ReadUInt16LittleEndian(src[16..]),
            currentRound,
            totalRounds);
        return true;
    }

    public static bool TryEncodeBoardSnapshot(byte senderId, in BoardSnapshotMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 19 + Board.GridNibblesLength;
        if (msg.GridNibbles is null || msg.GridNibbles.Length != Board.GridNibblesLength || dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.BoardSnapshot, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.Seq);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[6..], msg.Score);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[10..], msg.Lines);
        BinaryPrimitives.WriteInt16LittleEndian(dest[12..], msg.Combo);
        dest[14] = msg.PendingGarbage;
        dest[15] = msg.Flags;
        dest[16] = msg.HoldPiece;
        dest[17] = msg.ActivePiece;
        dest[18] = msg.ActiveRot;
        dest[19] = unchecked((byte)msg.ActiveX);
        dest[20] = unchecked((byte)msg.ActiveY);
        msg.GridNibbles.AsSpan().CopyTo(dest[21..(21 + Board.GridNibblesLength)]);
        written = total;
        return true;
    }

    public static bool TryDecodeBoardSnapshot(ReadOnlySpan<byte> src, out byte senderId, out BoardSnapshotMessage msg)
    {
        msg = default;
        const int total = HeaderSize + 19 + Board.GridNibblesLength;
        if (!TryReadExactType(src, MessageType.BoardSnapshot, out senderId) || src.Length != total)
        {
            return false;
        }

        var nibbles = new byte[Board.GridNibblesLength];
        src[21..(21 + Board.GridNibblesLength)].CopyTo(nibbles);

        msg = new BoardSnapshotMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(src[2..]),
            BinaryPrimitives.ReadUInt32LittleEndian(src[6..]),
            BinaryPrimitives.ReadUInt16LittleEndian(src[10..]),
            BinaryPrimitives.ReadInt16LittleEndian(src[12..]),
            src[14],
            src[15],
            src[16],
            src[17],
            src[18],
            unchecked((sbyte)src[19]),
            unchecked((sbyte)src[20]),
            nibbles);
        return true;
    }

    public static bool TryEncodeGarbageAttack(byte senderId, in GarbageAttackMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 12;
        if (dest.Length < total || msg.Lines == 0 || msg.HoleColumn >= Board.Width)
        {
            return false;
        }

        WriteHeader(dest, MessageType.GarbageAttack, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.MatchId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[6..], msg.AttackSeq);
        dest[10] = msg.TargetPlayerId;
        dest[11] = msg.Lines;
        dest[12] = msg.HoleColumn;
        dest[13] = (byte)msg.ReasonCode;
        written = total;
        return true;
    }

    public static bool TryDecodeGarbageAttack(ReadOnlySpan<byte> src, out byte senderId, out GarbageAttackMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.GarbageAttack, out senderId) || src.Length != HeaderSize + 12)
        {
            return false;
        }

        var lines = src[11];
        var hole = src[12];
        var reasonRaw = src[13];
        if (lines == 0 || hole >= Board.Width || reasonRaw > (byte)AttackReasonCode.PerfectClear)
        {
            return false;
        }

        msg = new GarbageAttackMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(src[2..]),
            BinaryPrimitives.ReadUInt32LittleEndian(src[6..]),
            src[10],
            lines,
            hole,
            (AttackReasonCode)reasonRaw);
        return true;
    }

    public static bool TryEncodePlayerTopOut(byte senderId, in PlayerTopOutMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 15;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.PlayerTopOut, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.MatchId);
        dest[6] = msg.PlayerId;
        BinaryPrimitives.WriteUInt32LittleEndian(dest[7..], msg.FinalScore);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[11..], msg.FinalLines);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[13..], msg.ElapsedMs);
        written = total;
        return true;
    }

    public static bool TryDecodePlayerTopOut(ReadOnlySpan<byte> src, out byte senderId, out PlayerTopOutMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.PlayerTopOut, out senderId) || src.Length != HeaderSize + 15)
        {
            return false;
        }

        msg = new PlayerTopOutMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(src[2..]),
            src[6],
            BinaryPrimitives.ReadUInt32LittleEndian(src[7..]),
            BinaryPrimitives.ReadUInt16LittleEndian(src[11..]),
            BinaryPrimitives.ReadUInt32LittleEndian(src[13..]));
        return true;
    }

    public static bool TryEncodeMatchResult(byte senderId, in MatchResultMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 23;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.MatchResult, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.MatchId);
        dest[6] = msg.WinnerPlayerId;
        dest[7] = (byte)msg.Reason;
        BinaryPrimitives.WriteUInt32LittleEndian(dest[8..], msg.Score0);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[12..], msg.Score1);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[16..], msg.Lines0);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[18..], msg.Lines1);
        dest[20] = msg.CurrentRound;
        dest[21] = msg.TotalRounds;
        dest[22] = msg.Wins0;
        dest[23] = msg.Wins1;
        dest[24] = msg.IsSeriesFinal ? (byte)1 : (byte)0;
        written = total;
        return true;
    }

    public static bool TryDecodeMatchResult(ReadOnlySpan<byte> src, out byte senderId, out MatchResultMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.MatchResult, out senderId) || src.Length != HeaderSize + 23)
        {
            return false;
        }

        var reasonRaw = src[7];
        if (reasonRaw > (byte)MatchResultReason.Disconnect)
        {
            return false;
        }

        msg = new MatchResultMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(src[2..]),
            src[6],
            (MatchResultReason)reasonRaw,
            BinaryPrimitives.ReadUInt32LittleEndian(src[8..]),
            BinaryPrimitives.ReadUInt32LittleEndian(src[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(src[16..]),
            BinaryPrimitives.ReadUInt16LittleEndian(src[18..]),
            src[20],
            src[21],
            src[22],
            src[23],
            src[24] != 0);
        return true;
    }

    public static bool TryEncodeRematchRequest(byte senderId, in RematchRequestMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 6;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.RematchRequest, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.MatchId);
        dest[6] = msg.PlayerId;
        dest[7] = msg.WantRematch ? (byte)1 : (byte)0;
        written = total;
        return true;
    }

    public static bool TryDecodeRematchRequest(ReadOnlySpan<byte> src, out byte senderId, out RematchRequestMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.RematchRequest, out senderId) || src.Length != HeaderSize + 6)
        {
            return false;
        }

        msg = new RematchRequestMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(src[2..]),
            src[6],
            src[7] != 0);
        return true;
    }

    public static bool TryEncodePing(byte senderId, in PingMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 4;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.Ping, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.TimestampMs);
        written = total;
        return true;
    }

    public static bool TryDecodePing(ReadOnlySpan<byte> src, out byte senderId, out PingMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.Ping, out senderId) || src.Length != HeaderSize + 4)
        {
            return false;
        }

        msg = new PingMessage(BinaryPrimitives.ReadUInt32LittleEndian(src[2..]));
        return true;
    }

    public static bool TryEncodePong(byte senderId, in PongMessage msg, Span<byte> dest, out int written)
    {
        written = 0;
        const int total = HeaderSize + 4;
        if (dest.Length < total)
        {
            return false;
        }

        WriteHeader(dest, MessageType.Pong, senderId);
        BinaryPrimitives.WriteUInt32LittleEndian(dest[2..], msg.EchoTimestampMs);
        written = total;
        return true;
    }

    public static bool TryDecodePong(ReadOnlySpan<byte> src, out byte senderId, out PongMessage msg)
    {
        msg = default;
        if (!TryReadExactType(src, MessageType.Pong, out senderId) || src.Length != HeaderSize + 4)
        {
            return false;
        }

        msg = new PongMessage(BinaryPrimitives.ReadUInt32LittleEndian(src[2..]));
        return true;
    }

    private static void WriteHeader(Span<byte> dest, MessageType type, byte senderId)
    {
        dest[0] = (byte)type;
        dest[1] = senderId;
    }

    private static bool TryReadExactType(ReadOnlySpan<byte> src, MessageType expected, out byte senderId)
    {
        senderId = 0;
        if (!TryReadHeader(src, out var actual, out senderId))
        {
            return false;
        }

        return actual == expected;
    }
}
