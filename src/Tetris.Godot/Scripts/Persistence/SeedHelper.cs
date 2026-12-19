using System.Diagnostics;

namespace Tetris.Godot.Persistence;

/// <summary>
/// Non-OpenSSL seed generator safe for Android linux-bionic NativeAOT.
/// </summary>
public static class SeedHelper
{
    public static uint CreateSeed()
    {
        ulong z = (ulong)Stopwatch.GetTimestamp()
            ^ ((ulong)Environment.TickCount64 << 17)
            ^ ((ulong)Environment.ProcessId * 0x9E3779B97F4A7C15UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        var seed = (uint)(z ^ (z >> 32));
        return seed == 0 ? 1u : seed;
    }
}
