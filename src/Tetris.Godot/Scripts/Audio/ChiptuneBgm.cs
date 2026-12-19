using Godot;

namespace Tetris.Godot.Audio;

/// <summary>
/// Pure C# 4-channel FC/NES APU-style chiptune synthesizer playing public-domain Korobeiniki (Tetris Theme A).
/// Ch1: Lead Square (50%/25%), Ch2: Harmony Square (25%), Ch3: Triangle Bass, Ch4: Managed 15-bit LFSR Noise.
/// </summary>
public static class ChiptuneBgm
{
    private const int SampleRate = 22050;
    private const int NormalBpm = 144;
    private const int FastBpm = 172;

    // MIDI note numbers (0 = rest)
    private const byte R = 0;
    private const byte E2 = 40, A2 = 45, Gs2 = 44, D3 = 50, C3 = 48, E3 = 52, Gs3 = 56, A3 = 57, B3 = 59;
    private const byte C4 = 60, D4 = 62, E4 = 64, F4 = 65, G4 = 67, Gs4 = 68, A4 = 69, B4 = 71;
    private const byte C5 = 72, D5 = 74, E5 = 76, F5 = 77, G5 = 79, Gs5 = 80, A5 = 81;

    private readonly record struct NoteEvent(byte Midi, byte EighthLen);

    // Part A (8 bars = 64 eighth notes)
    private static readonly NoteEvent[] LeadPartA =
    [
        // Bar 1
        new(E5, 2), new(B4, 1), new(C5, 1), new(D5, 2), new(C5, 1), new(B4, 1),
        // Bar 2
        new(A4, 2), new(A4, 1), new(C5, 1), new(E5, 2), new(D5, 1), new(C5, 1),
        // Bar 3
        new(B4, 2), new(B4, 1), new(C5, 1), new(D5, 2), new(E5, 2),
        // Bar 4
        new(C5, 2), new(A4, 2), new(A4, 2), new(R, 2),
        // Bar 5
        new(R, 1), new(D5, 2), new(F5, 1), new(A5, 2), new(G5, 1), new(F5, 1),
        // Bar 6
        new(E5, 2), new(E5, 1), new(C5, 1), new(E5, 2), new(D5, 1), new(C5, 1),
        // Bar 7
        new(B4, 2), new(B4, 1), new(C5, 1), new(D5, 2), new(E5, 2),
        // Bar 8
        new(C5, 2), new(A4, 2), new(A4, 2), new(R, 2),
    ];

    private static readonly NoteEvent[] HarmPartA =
    [
        // Bar 1
        new(B4, 2), new(Gs4, 1), new(A4, 1), new(B4, 2), new(A4, 1), new(Gs4, 1),
        // Bar 2
        new(E4, 2), new(E4, 1), new(A4, 1), new(C5, 2), new(B4, 1), new(A4, 1),
        // Bar 3
        new(Gs4, 2), new(Gs4, 1), new(A4, 1), new(B4, 2), new(C5, 2),
        // Bar 4
        new(A4, 2), new(E4, 2), new(E4, 2), new(R, 2),
        // Bar 5
        new(R, 1), new(F4, 2), new(A4, 1), new(D5, 2), new(C5, 1), new(A4, 1),
        // Bar 6
        new(C5, 2), new(C5, 1), new(A4, 1), new(C5, 2), new(B4, 1), new(A4, 1),
        // Bar 7
        new(Gs4, 2), new(Gs4, 1), new(A4, 1), new(B4, 2), new(C5, 2),
        // Bar 8
        new(A4, 2), new(E4, 2), new(E4, 2), new(R, 2),
    ];

    private static readonly NoteEvent[] BassPartA =
    [
        // Bar 1: E
        new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1),
        // Bar 2: Am
        new(A2, 1), new(A3, 1), new(A2, 1), new(A3, 1), new(A2, 1), new(A3, 1), new(A2, 1), new(A3, 1),
        // Bar 3: G# / E
        new(Gs2, 1), new(Gs3, 1), new(Gs2, 1), new(Gs3, 1), new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1),
        // Bar 4: Am
        new(A2, 1), new(A3, 1), new(A2, 1), new(A3, 1), new(A2, 1), new(A3, 1), new(A2, 1), new(R, 1),
        // Bar 5: Dm
        new(D3, 1), new(D3, 1), new(A2, 1), new(D3, 1), new(D3, 1), new(F4, 1), new(D3, 1), new(A2, 1),
        // Bar 6: C
        new(C3, 1), new(C3, 1), new(G4, 1), new(C3, 1), new(C3, 1), new(E3, 1), new(C3, 1), new(E3, 1),
        // Bar 7: E
        new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1), new(E2, 1), new(E3, 1),
        // Bar 8: Am
        new(A2, 1), new(A3, 1), new(A2, 1), new(A3, 1), new(A2, 1), new(E3, 1), new(A2, 1), new(R, 1),
    ];

    // Part B (8 bars = 64 eighth notes)
    private static readonly NoteEvent[] LeadPartB =
    [
        new(E5, 4), new(C5, 4),
        new(D5, 4), new(B4, 4),
        new(C5, 4), new(A4, 4),
        new(Gs4, 4), new(B4, 2), new(R, 2),
        new(E5, 4), new(C5, 4),
        new(D5, 4), new(B4, 4),
        new(C5, 2), new(E5, 2), new(A5, 4),
        new(Gs5, 4), new(R, 4),
    ];

    private static readonly NoteEvent[] HarmPartB =
    [
        new(C5, 4), new(A4, 4),
        new(B4, 4), new(Gs4, 4),
        new(A4, 4), new(E4, 4),
        new(E4, 4), new(Gs4, 2), new(R, 2),
        new(C5, 4), new(A4, 4),
        new(B4, 4), new(Gs4, 4),
        new(A4, 2), new(C5, 2), new(E5, 4),
        new(E5, 4), new(R, 4),
    ];

    private static readonly NoteEvent[] BassPartB =
    [
        new(A2, 2), new(E3, 2), new(A2, 2), new(E3, 2),
        new(Gs2, 2), new(E3, 2), new(Gs2, 2), new(E3, 2),
        new(A2, 2), new(E3, 2), new(A2, 2), new(E3, 2),
        new(Gs2, 2), new(E3, 2), new(E2, 2), new(B3, 2),
        new(A2, 2), new(E3, 2), new(A2, 2), new(E3, 2),
        new(Gs2, 2), new(E3, 2), new(Gs2, 2), new(E3, 2),
        new(A2, 2), new(C4, 2), new(A2, 2), new(E3, 2),
        new(E2, 2), new(Gs3, 2), new(B3, 2), new(E3, 2),
    ];

    public static AudioStreamWav CreateNormal() => RenderLoop(NormalBpm, leadDuty: 0.50f);

    public static AudioStreamWav CreateFast() => RenderLoop(FastBpm, leadDuty: 0.25f);

    private static AudioStreamWav RenderLoop(int bpm, float leadDuty)
    {
        var lead = Concat(LeadPartA, LeadPartA, LeadPartB);
        var harm = Concat(HarmPartA, HarmPartA, HarmPartB);
        var bass = Concat(BassPartA, BassPartA, BassPartB);

        var eighthSeconds = 60.0 / bpm / 2.0;
        var samplesPerEighth = Math.Max(1, (int)Math.Round(SampleRate * eighthSeconds));
        const int totalEighths = 64 * 3; // A + A + B = 192 eighth notes
        var totalSamples = totalEighths * samplesPerEighth;

        var ch1Freqs = ExpandTrack(lead, totalEighths);
        var ch1Pos = ExpandOffsets(lead, totalEighths);
        var ch1Len = ExpandLengths(lead, totalEighths);

        var ch2Freqs = ExpandTrack(harm, totalEighths);
        var ch2Pos = ExpandOffsets(harm, totalEighths);
        var ch2Len = ExpandLengths(harm, totalEighths);

        var ch3Freqs = ExpandTrack(bass, totalEighths);

        var pcm = new short[totalSamples];
        var p1 = 0f;
        var p2 = 0f;
        var p3 = 0f;
        ushort lfsr = 0x7FFF;

        for (var e = 0; e < totalEighths; e++)
        {
            var f1 = ch1Freqs[e];
            var f2 = ch2Freqs[e];
            var f3 = ch3Freqs[e];

            // Simple 8-bit drum pattern on noise channel: kick/hat accents on off-beats
            var isSnare = (e % 4) == 2;
            var isHat = (e % 2) == 1;

            var startSample = e * samplesPerEighth;
            for (var i = 0; i < samplesPerEighth; i++)
            {
                var mixed = 0f;

                // Ch1: Lead Square
                if (f1 > 0f)
                {
                    p1 += f1 / SampleRate;
                    if (p1 >= 1f) p1 -= MathF.Floor(p1);
                    var noteT = (ch1Pos[e] + (float)i / samplesPerEighth) / Math.Max(1, ch1Len[e]);
                    var env1 = Math.Max(0.18f, 1f - noteT * 0.65f);
                    if (i < 30) env1 *= i / 30f;
                    mixed += (p1 < leadDuty ? 1f : -1f) * env1 * 0.21f;
                }

                // Ch2: Harmony Square (25% duty)
                if (f2 > 0f)
                {
                    p2 += f2 / SampleRate;
                    if (p2 >= 1f) p2 -= MathF.Floor(p2);
                    var noteT = (ch2Pos[e] + (float)i / samplesPerEighth) / Math.Max(1, ch2Len[e]);
                    var env2 = Math.Max(0.14f, 1f - noteT * 0.72f);
                    mixed += (p2 < 0.25f ? 1f : -1f) * env2 * 0.11f;
                }

                // Ch3: Triangle Bassline
                if (f3 > 0f)
                {
                    p3 += f3 / SampleRate;
                    if (p3 >= 1f) p3 -= MathF.Floor(p3);
                    var tri = 1f - 4f * MathF.Abs(p3 - 0.5f);
                    // Quantize slightly to evoke NES 4-bit triangle stepping
                    tri = MathF.Round(tri * 7.5f) / 7.5f;
                    mixed += tri * 0.28f;
                }

                // Ch4: LFSR Noise Percussion
                if (isSnare && i < samplesPerEighth * 0.45f)
                {
                    if ((i & 3) == 0)
                    {
                        var bit = ((lfsr >> 0) ^ (lfsr >> 1)) & 1;
                        lfsr = (ushort)((lfsr >> 1) | (bit << 14));
                    }

                    var noiseEnv = 1f - i / (samplesPerEighth * 0.45f);
                    mixed += ((lfsr & 1) == 0 ? 1f : -1f) * noiseEnv * noiseEnv * 0.11f;
                }
                else if (isHat && i < samplesPerEighth * 0.16f)
                {
                    var bit = ((lfsr >> 0) ^ (lfsr >> 1)) & 1;
                    lfsr = (ushort)((lfsr >> 1) | (bit << 14));
                    var hatEnv = 1f - i / (samplesPerEighth * 0.16f);
                    mixed += ((lfsr & 1) == 0 ? 1f : -1f) * hatEnv * 0.045f;
                }

                pcm[startSample + i] = (short)(Math.Clamp(mixed, -1f, 1f) * 32767f);
            }
        }

        var bytes = new byte[pcm.Length * 2];
        Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = bytes,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopBegin = 0,
            LoopEnd = totalSamples,
        };
    }

    private static NoteEvent[] Concat(params NoteEvent[][] parts)
    {
        var len = 0;
        foreach (var p in parts)
        {
            len += p.Length;
        }

        var res = new NoteEvent[len];
        var offset = 0;
        foreach (var p in parts)
        {
            Array.Copy(p, 0, res, offset, p.Length);
            offset += p.Length;
        }

        return res;
    }

    private static float[] ExpandTrack(NoteEvent[] events, int totalEighths)
    {
        var freqs = new float[totalEighths];
        var cursor = 0;
        foreach (var ev in events)
        {
            var freq = ev.Midi == R ? 0f : MidiToFreq(ev.Midi);
            for (var i = 0; i < ev.EighthLen && cursor < totalEighths; i++)
            {
                freqs[cursor++] = freq;
            }
        }

        return freqs;
    }

    private static int[] ExpandOffsets(NoteEvent[] events, int totalEighths)
    {
        var offsets = new int[totalEighths];
        var cursor = 0;
        foreach (var ev in events)
        {
            for (var i = 0; i < ev.EighthLen && cursor < totalEighths; i++)
            {
                offsets[cursor++] = i;
            }
        }

        return offsets;
    }

    private static int[] ExpandLengths(NoteEvent[] events, int totalEighths)
    {
        var lengths = new int[totalEighths];
        var cursor = 0;
        foreach (var ev in events)
        {
            for (var i = 0; i < ev.EighthLen && cursor < totalEighths; i++)
            {
                lengths[cursor++] = ev.EighthLen;
            }
        }

        return lengths;
    }

    private static float MidiToFreq(byte midi) => 440f * MathF.Pow(2f, (midi - 69) / 12f);
}
