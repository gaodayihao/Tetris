using Tetris.Core.Model;
using Tetris.Core.Protocol;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class ProtocolCodecTests
{
    [Fact]
    public void BoardNibblesRoundTripMatchesExactly()
    {
        var src = new Board();
        src.SetCell(0, 0, CellKind.I);
        src.SetCell(9, 0, CellKind.Garbage);
        src.SetCell(4, 19, CellKind.T);
        src.SetCell(5, 21, CellKind.L);
        // Row 22 is outside snapshot range and should not be unpacked
        src.SetCell(3, 22, CellKind.Z);

        Span<byte> packed = stackalloc byte[Board.GridNibblesLength];
        src.PackNibbles(packed);

        var dst = new Board();
        dst.UnpackNibbles(packed);

        Assert.Equal(CellKind.I, dst.GetCell(0, 0));
        Assert.Equal(CellKind.Garbage, dst.GetCell(9, 0));
        Assert.Equal(CellKind.T, dst.GetCell(4, 19));
        Assert.Equal(CellKind.L, dst.GetCell(5, 21));
        Assert.Equal(CellKind.Empty, dst.GetCell(3, 22));
    }

    [Fact]
    public void DiscoveryBeaconRoundTripAndValidation()
    {
        var beacon = new DiscoveryBeacon(0x12345678u, 47889, 1, 2, RoomState.Lobby, "玩家A", "热点对战房");
        Span<byte> buf = stackalloc byte[ProtocolConstants.MaxBeaconBytes];

        Assert.True(DiscoveryBeaconCodec.TryEncode(beacon, buf, out var written));
        Assert.True(DiscoveryBeaconCodec.TryDecode(buf[..written], out var decoded));
        Assert.Equal(beacon, decoded);

        // Corrupt magic
        buf[0] = (byte)'X';
        Assert.False(DiscoveryBeaconCodec.TryDecode(buf[..written], out _));

        // Oversized UTF-8 name rejected
        var tooLong = beacon with { HostName = new string('中', 12) }; // 36 bytes > 32
        Assert.False(DiscoveryBeaconCodec.TryEncode(tooLong, buf, out _));
    }

    [Fact]
    public void AllElevenENetMessagesRoundTripCleanly()
    {
        Span<byte> buf = stackalloc byte[256];

        // 0x01 Hello
        var hello = new HelloMessage(1, "Alice");
        Assert.True(NetProtocolCodec.TryEncodeHello(1, hello, buf, out var n));
        Assert.True(NetProtocolCodec.TryDecodeHello(buf[..n], out var s, out var dHello));
        Assert.Equal(1, s);
        Assert.Equal(hello, dHello);

        // 0x02 Welcome
        var welcome = new WelcomeMessage(1, RejectReason.Ok, "Host");
        Assert.True(NetProtocolCodec.TryEncodeWelcome(0, welcome, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodeWelcome(buf[..n], out s, out var dWelcome));
        Assert.Equal(0, s);
        Assert.Equal(welcome, dWelcome);

        // 0x03 ReadyState
        var ready = new ReadyStateMessage(1, true);
        Assert.True(NetProtocolCodec.TryEncodeReadyState(1, ready, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodeReadyState(buf[..n], out s, out var dReady));
        Assert.Equal(ready, dReady);

        // 0x04 MatchStart (default 2000ms/5 rounds and unlimited 0ms/20 rounds)
        var start = new MatchStartMessage(77u, 111u, 222u, 3000, 2000, 2, 5);
        Assert.True(NetProtocolCodec.TryEncodeMatchStart(0, start, buf, out n));
        Assert.Equal(20, n);
        Assert.True(NetProtocolCodec.TryDecodeMatchStart(buf[..n], out s, out var dStart));
        Assert.Equal(start, dStart);

        var startUnlimited = new MatchStartMessage(78u, 111u, 222u, 3000, 0, 1, 20);
        Assert.True(NetProtocolCodec.TryEncodeMatchStart(0, startUnlimited, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodeMatchStart(buf[..n], out s, out var dStartUnlimited));
        Assert.Equal(startUnlimited, dStartUnlimited);

        // 0x05 BoardSnapshot
        var nibbles = new byte[Board.GridNibblesLength];
        for (var i = 0; i < nibbles.Length; i++)
        {
            nibbles[i] = (byte)(i & 0x77);
        }
        var snap = new BoardSnapshotMessage(9u, 12345u, 42, 3, 5, BoardSnapshotMessage.FlagBackToBack | BoardSnapshotMessage.FlagHasHold, 3, 1, 2, -1, 18, nibbles);
        Assert.True(NetProtocolCodec.TryEncodeBoardSnapshot(1, snap, buf, out n));
        Assert.Equal(131, n);
        Assert.True(NetProtocolCodec.TryDecodeBoardSnapshot(buf[..n], out s, out var dSnap));
        Assert.Equal(snap.Seq, dSnap.Seq);
        Assert.Equal(snap.Score, dSnap.Score);
        Assert.Equal(snap.Lines, dSnap.Lines);
        Assert.Equal(snap.Combo, dSnap.Combo);
        Assert.Equal(snap.PendingGarbage, dSnap.PendingGarbage);
        Assert.Equal(snap.Flags, dSnap.Flags);
        Assert.Equal(snap.HoldPiece, dSnap.HoldPiece);
        Assert.Equal(snap.ActivePiece, dSnap.ActivePiece);
        Assert.Equal(snap.ActiveRot, dSnap.ActiveRot);
        Assert.Equal(snap.ActiveX, dSnap.ActiveX);
        Assert.Equal(snap.ActiveY, dSnap.ActiveY);
        Assert.Equal(snap.GridNibbles, dSnap.GridNibbles);

        // 0x06 GarbageAttack
        var atk = new GarbageAttackMessage(77u, 5u, 1, 4, 6, AttackReasonCode.TSpin);
        Assert.True(NetProtocolCodec.TryEncodeGarbageAttack(0, atk, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodeGarbageAttack(buf[..n], out s, out var dAtk));
        Assert.Equal(atk, dAtk);

        // 0x07 PlayerTopOut
        var topOut = new PlayerTopOutMessage(77u, 1, 5000u, 18, 65432u);
        Assert.True(NetProtocolCodec.TryEncodePlayerTopOut(1, topOut, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodePlayerTopOut(buf[..n], out s, out var dTopOut));
        Assert.Equal(topOut, dTopOut);

        // 0x08 MatchResult (inter-round and series final)
        var result = new MatchResultMessage(77u, 0, MatchResultReason.TopOut, 9999u, 5000u, 32, 18, 2, 5, 2, 0, false);
        Assert.True(NetProtocolCodec.TryEncodeMatchResult(0, result, buf, out n));
        Assert.Equal(25, n);
        Assert.True(NetProtocolCodec.TryDecodeMatchResult(buf[..n], out s, out var dResult));
        Assert.Equal(result, dResult);

        var finalResult = result with { CurrentRound = 5, TotalRounds = 5, Wins0 = 3, Wins1 = 2, IsSeriesFinal = true };
        Assert.True(NetProtocolCodec.TryEncodeMatchResult(0, finalResult, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodeMatchResult(buf[..n], out s, out var dFinalResult));
        Assert.Equal(finalResult, dFinalResult);

        // 0x09 RematchRequest
        var rematch = new RematchRequestMessage(77u, 1, true);
        Assert.True(NetProtocolCodec.TryEncodeRematchRequest(1, rematch, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodeRematchRequest(buf[..n], out s, out var dRematch));
        Assert.Equal(rematch, dRematch);

        // 0x0A Ping
        var ping = new PingMessage(123456u);
        Assert.True(NetProtocolCodec.TryEncodePing(0, ping, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodePing(buf[..n], out s, out var dPing));
        Assert.Equal(ping, dPing);

        // 0x0B Pong
        var pong = new PongMessage(123456u);
        Assert.True(NetProtocolCodec.TryEncodePong(1, pong, buf, out n));
        Assert.True(NetProtocolCodec.TryDecodePong(buf[..n], out s, out var dPong));
        Assert.Equal(pong, dPong);
    }

    [Fact]
    public void RejectsInvalidGarbageAttackParameters()
    {
        Span<byte> buf = stackalloc byte[64];
        var zeroLines = new GarbageAttackMessage(1u, 1u, 1, 0, 5, AttackReasonCode.Normal);
        Assert.False(NetProtocolCodec.TryEncodeGarbageAttack(0, zeroLines, buf, out _));

        var badHole = new GarbageAttackMessage(1u, 1u, 1, 2, 10, AttackReasonCode.Normal);
        Assert.False(NetProtocolCodec.TryEncodeGarbageAttack(0, badHole, buf, out _));
    }

    [Fact]
    public void RejectsInvalidMatchStartRounds()
    {
        Span<byte> buf = stackalloc byte[64];
        var zeroRound = new MatchStartMessage(1u, 1u, 2u, 3000, 2000, 0, 5);
        Assert.False(NetProtocolCodec.TryEncodeMatchStart(0, zeroRound, buf, out _));

        var roundExceedsTotal = new MatchStartMessage(1u, 1u, 2u, 3000, 2000, 6, 5);
        Assert.False(NetProtocolCodec.TryEncodeMatchStart(0, roundExceedsTotal, buf, out _));
    }
}
