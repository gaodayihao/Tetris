namespace Tetris.Core.Protocol;

public readonly record struct HelloMessage(byte ProtocolVersion, string PlayerName);

public readonly record struct WelcomeMessage(byte AssignedPlayerId, RejectReason RejectReason, string HostName);

public readonly record struct ReadyStateMessage(byte PlayerId, bool IsReady);

public readonly record struct MatchStartMessage(
    uint MatchId,
    uint SeedPlayer0,
    uint SeedPlayer1,
    ushort CountdownMs,
    ushort ComboTimeoutMs = 2000,
    byte CurrentRound = 1,
    byte TotalRounds = 5);

public readonly record struct BoardSnapshotMessage(
    uint Seq,
    uint Score,
    ushort Lines,
    short Combo,
    byte PendingGarbage,
    byte Flags,
    byte HoldPiece,
    byte ActivePiece,
    byte ActiveRot,
    sbyte ActiveX,
    sbyte ActiveY,
    byte[] GridNibbles)
{
    public const byte FlagBackToBack = 1 << 0;
    public const byte FlagHasHold = 1 << 1;
}

public readonly record struct GarbageAttackMessage(
    uint MatchId,
    uint AttackSeq,
    byte TargetPlayerId,
    byte Lines,
    byte HoleColumn,
    AttackReasonCode ReasonCode);

public readonly record struct PlayerTopOutMessage(
    uint MatchId,
    byte PlayerId,
    uint FinalScore,
    ushort FinalLines,
    uint ElapsedMs);

public readonly record struct MatchResultMessage(
    uint MatchId,
    byte WinnerPlayerId,
    MatchResultReason Reason,
    uint Score0,
    uint Score1,
    ushort Lines0,
    ushort Lines1,
    byte CurrentRound = 1,
    byte TotalRounds = 5,
    byte Wins0 = 0,
    byte Wins1 = 0,
    bool IsSeriesFinal = false)
{
    public const byte DrawWinnerId = 255;
}

public readonly record struct RematchRequestMessage(uint MatchId, byte PlayerId, bool WantRematch);

public readonly record struct PingMessage(uint TimestampMs);

public readonly record struct PongMessage(uint EchoTimestampMs);
