namespace Tetris.Core.Protocol;

public enum MessageType : byte
{
    Hello = 0x01,
    Welcome = 0x02,
    ReadyState = 0x03,
    MatchStart = 0x04,
    BoardSnapshot = 0x05,
    GarbageAttack = 0x06,
    PlayerTopOut = 0x07,
    MatchResult = 0x08,
    RematchRequest = 0x09,
    Ping = 0x0A,
    Pong = 0x0B,
}

public enum RejectReason : byte
{
    Ok = 0,
    Full = 1,
    VersionMismatch = 2,
    InMatch = 3,
}

public enum AttackReasonCode : byte
{
    Normal = 0,
    Tetris = 1,
    TSpin = 2,
    TSpinMini = 3,
    PerfectClear = 4,
}

public enum MatchResultReason : byte
{
    TopOut = 0,
    Disconnect = 1,
}
