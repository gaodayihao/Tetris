namespace Tetris.Core.Protocol;

public static class ProtocolConstants
{
    public const int DiscoveryPort = 47888;
    public const int GamePort = 47889;
    public const byte ProtocolVersion = 1;
    public const int MaxBeaconBytes = 256;
    public const int MaxNameBytes = 32;

    public static ReadOnlySpan<byte> BeaconMagic => "TTR1"u8;
}
