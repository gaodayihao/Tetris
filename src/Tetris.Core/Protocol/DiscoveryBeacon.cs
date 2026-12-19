namespace Tetris.Core.Protocol;

public enum RoomState : byte
{
    Lobby = 0,
    Countdown = 1,
    Playing = 2,
    Result = 3,
}

public readonly record struct DiscoveryBeacon(
    uint RoomId,
    ushort GamePort,
    byte PlayerCount,
    byte MaxPlayers,
    RoomState State,
    string HostName,
    string RoomName);
