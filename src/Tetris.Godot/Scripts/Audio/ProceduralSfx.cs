using Godot;

namespace Tetris.Godot.Audio;

public enum SfxKind
{
    Move,
    Rotate,
    SoftDrop,
    HardDrop,
    Lock,
    Hold,
    LineClear,
    Tetris,
    TSpin,
    BackToBack,
    GarbageWarn,
    GarbageRise,
    GameOver,
    SprintWin,
    UiClick,
}

/// <summary>
/// Pure managed PCM synthesizer producing crisp retro 16-bit mono SFX as AudioStreamWav buffers.
/// </summary>
public static class ProceduralSfx
{
    private const int SampleRate = 22050;

    public static Dictionary<SfxKind, AudioStreamWav> CreateBank()
    {
        return new Dictionary<SfxKind, AudioStreamWav>
        {
            [SfxKind.Move] = Tone(0.032f, 260f, 220f, 0.22f, Wave.Square),
            [SfxKind.Rotate] = Tone(0.055f, 360f, 520f, 0.24f, Wave.Square),
            [SfxKind.SoftDrop] = Tone(0.025f, 180f, 140f, 0.14f, Wave.Triangle),
            [SfxKind.HardDrop] = HardDropSfx(),
            [SfxKind.Lock] = Tone(0.045f, 130f, 75f, 0.24f, Wave.Triangle),
            [SfxKind.Hold] = Arpeggio([330f, 440f, 554f], 0.032f, 0.22f, Wave.Square),
            [SfxKind.LineClear] = Arpeggio([523.25f, 659.25f, 783.99f], 0.06f, 0.30f, Wave.Square),
            [SfxKind.Tetris] = Arpeggio([523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f], 0.065f, 0.35f, Wave.Square),
            [SfxKind.TSpin] = Arpeggio([440f, 554.37f, 659.25f, 880f], 0.055f, 0.36f, Wave.Square),
            [SfxKind.BackToBack] = Arpeggio([659.25f, 880f, 1174.66f], 0.055f, 0.30f, Wave.Square),
            [SfxKind.GarbageWarn] = Arpeggio([240f, 190f, 240f], 0.055f, 0.28f, Wave.Square),
            [SfxKind.GarbageRise] = GarbageRiseSfx(),
            [SfxKind.GameOver] = Arpeggio([392f, 349.23f, 311.13f, 261.63f, 196f], 0.12f, 0.32f, Wave.Square),
            [SfxKind.SprintWin] = Arpeggio([523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f], 0.085f, 0.34f, Wave.Square),
            [SfxKind.UiClick] = Tone(0.030f, 620f, 780f, 0.18f, Wave.Square),
        };
    }

    public static AudioStreamWav CreateComboSfx(int combo)
    {
        var semitones = Math.Clamp(combo, 0, 12);
        var baseFreq = 440f * MathF.Pow(2f, semitones / 12f);
        return Arpeggio([baseFreq, baseFreq * 1.25f], 0.045f, 0.26f, Wave.Square);
    }

    private enum Wave
    {
        Square,
        Triangle,
    }

    private static AudioStreamWav Tone(float duration, float startFreq, float endFreq, float gain, Wave wave)
    {
        var count = Math.Max(1, (int)(SampleRate * duration));
        var samples = new short[count];
        var phase = 0f;

        for (var i = 0; i < count; i++)
        {
            var t = (float)i / count;
            var freq = startFreq + (endFreq - startFreq) * t;
            phase += freq / SampleRate;
            if (phase >= 1f)
            {
                phase -= MathF.Floor(phase);
            }

            var env = 1f - t;
            var raw = SampleWave(wave, phase) * env * gain;
            samples[i] = ToPcm16(raw);
        }

        return BuildWav(samples);
    }

    private static AudioStreamWav Arpeggio(float[] freqs, float noteLen, float gain, Wave wave)
    {
        var noteSamples = Math.Max(1, (int)(SampleRate * noteLen));
        var total = noteSamples * freqs.Length;
        var samples = new short[total];
        var phase = 0f;

        for (var n = 0; n < freqs.Length; n++)
        {
            var freq = freqs[n];
            for (var i = 0; i < noteSamples; i++)
            {
                var t = (float)i / noteSamples;
                phase += freq / SampleRate;
                if (phase >= 1f)
                {
                    phase -= MathF.Floor(phase);
                }

                var attack = Math.Min(1f, i / 40f);
                var env = attack * (1f - t * 0.65f);
                samples[n * noteSamples + i] = ToPcm16(SampleWave(wave, phase) * env * gain);
            }
        }

        return BuildWav(samples);
    }

    private static AudioStreamWav HardDropSfx()
    {
        var count = (int)(SampleRate * 0.09f);
        var samples = new short[count];
        ushort lfsr = 0x5A3C;
        var phase = 0f;

        for (var i = 0; i < count; i++)
        {
            var t = (float)i / count;
            var freq = 180f - 125f * t;
            phase += freq / SampleRate;
            if (phase >= 1f)
            {
                phase -= MathF.Floor(phase);
            }

            if ((i & 3) == 0)
            {
                lfsr = StepLfsr(lfsr);
            }

            var noise = (lfsr & 1) == 0 ? 1f : -1f;
            var env = (1f - t) * (1f - t);
            var mixed = (SampleWave(Wave.Triangle, phase) * 0.7f + noise * 0.3f) * env * 0.42f;
            samples[i] = ToPcm16(mixed);
        }

        return BuildWav(samples);
    }

    private static AudioStreamWav GarbageRiseSfx()
    {
        var count = (int)(SampleRate * 0.16f);
        var samples = new short[count];
        ushort lfsr = 0x1F2E;
        var phase = 0f;

        for (var i = 0; i < count; i++)
        {
            var t = (float)i / count;
            var freq = 95f + 55f * (1f - t);
            phase += freq / SampleRate;
            if (phase >= 1f)
            {
                phase -= MathF.Floor(phase);
            }

            if ((i & 7) == 0)
            {
                lfsr = StepLfsr(lfsr);
            }

            var noise = (lfsr & 1) == 0 ? 1f : -1f;
            var env = 1f - t * 0.7f;
            var mixed = (SampleWave(Wave.Square, phase) * 0.5f + noise * 0.5f) * env * 0.30f;
            samples[i] = ToPcm16(mixed);
        }

        return BuildWav(samples);
    }

    private static float SampleWave(Wave wave, float phase) => wave switch
    {
        Wave.Square => phase < 0.5f ? 1f : -1f,
        Wave.Triangle => 1f - 4f * MathF.Abs(phase - 0.5f),
        _ => 0f,
    };

    private static ushort StepLfsr(ushort lfsr)
    {
        var bit = ((lfsr >> 0) ^ (lfsr >> 1)) & 1;
        return (ushort)((lfsr >> 1) | (bit << 14));
    }

    private static short ToPcm16(float value)
    {
        var clamped = Math.Clamp(value, -1f, 1f);
        return (short)(clamped * 32767f);
    }

    private static AudioStreamWav BuildWav(short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = bytes,
            LoopMode = AudioStreamWav.LoopModeEnum.Disabled,
        };
    }
}
