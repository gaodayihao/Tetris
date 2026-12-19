namespace Tetris.Core.Rules;

/// <summary>
/// Pure managed deterministic PRNG (SplitMix32 seeding Xoshiro128++), zero OpenSSL/reflection dependencies.
/// </summary>
public struct DeterministicRng
{
    private uint _s0;
    private uint _s1;
    private uint _s2;
    private uint _s3;

    public DeterministicRng(uint seed)
    {
        var sm = seed == 0 ? 0x9E3779B9u : seed;
        _s0 = NextSplitMix(ref sm);
        _s1 = NextSplitMix(ref sm);
        _s2 = NextSplitMix(ref sm);
        _s3 = NextSplitMix(ref sm);
    }

    public uint NextUInt()
    {
        var result = RotateLeft(_s0 + _s3, 7) + _s0;
        var t = _s1 << 9;

        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;

        _s2 ^= t;
        _s3 = RotateLeft(_s3, 11);

        return result;
    }

    public int NextInt(int maxExclusive)
    {
        if (maxExclusive <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        }

        // Lemire fast range reduction avoids modulo bias for 32-bit uniform output.
        return (int)(((ulong)NextUInt() * (uint)maxExclusive) >> 32);
    }

    private static uint RotateLeft(uint value, int offset) =>
        (value << offset) | (value >> (32 - offset));

    private static uint NextSplitMix(ref uint state)
    {
        state += 0x9E3779B9u;
        var z = state;
        z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
        z = (z ^ (z >> 13)) * 0xC2B2AE35u;
        return z ^ (z >> 16);
    }
}
