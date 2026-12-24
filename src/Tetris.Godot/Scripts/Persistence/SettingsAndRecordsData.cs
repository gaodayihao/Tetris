using System.Text.Json.Serialization;

namespace Tetris.Godot.Persistence;

public sealed class SettingsData
{
    public int DasMs { get; set; } = 150;
    public int ArrMs { get; set; } = 33;
    public int SoftDropFactor { get; set; } = 20; // 0 = instant drop
    public float BgmVolume { get; set; } = 0.65f;
    public float SfxVolume { get; set; } = 0.85f;
    public bool BgmMuted { get; set; }
    public bool SfxMuted { get; set; }
    public bool ForceShowVirtualPad { get; set; }
    public bool UseClassicBlockSkin { get; set; }
    public bool SimpleEffectsMode { get; set; }
    public bool AutoRotateLandscape { get; set; } = true;
    public string PlayerName { get; set; } = "Player";

    // Customizable mobile layout settings (AOT-safe)
    public float VirtualPadScale { get; set; } = 1.0f;
    public float LeftPadOffsetX { get; set; }
    public float LeftPadOffsetY { get; set; }
    public float RightPadOffsetX { get; set; }
    public float RightPadOffsetY { get; set; }
    public float OpponentOffsetX { get; set; }
    public float OpponentOffsetY { get; set; }
    public float OpponentScale { get; set; } = 1.0f;
    public float TopLeftOffsetX { get; set; }
    public float TopLeftOffsetY { get; set; }

    public void ResetLayoutDefaults()
    {
        VirtualPadScale = 1.0f;
        LeftPadOffsetX = 0f;
        LeftPadOffsetY = 0f;
        RightPadOffsetX = 0f;
        RightPadOffsetY = 0f;
        OpponentOffsetX = 0f;
        OpponentOffsetY = 0f;
        OpponentScale = 1.0f;
        TopLeftOffsetX = 0f;
        TopLeftOffsetY = 0f;
    }

    public void Clamp()
    {
        DasMs = Math.Clamp(DasMs, 50, 300);
        ArrMs = Math.Clamp(ArrMs, 0, 100);
        SoftDropFactor = SoftDropFactor <= 0 ? 0 : Math.Clamp(SoftDropFactor, 5, 40);
        BgmVolume = Math.Clamp(BgmVolume, 0f, 1f);
        SfxVolume = Math.Clamp(SfxVolume, 0f, 1f);
        VirtualPadScale = float.IsNaN(VirtualPadScale) ? 1.0f : Math.Clamp(VirtualPadScale, 0.70f, 1.50f);
        LeftPadOffsetX = float.IsNaN(LeftPadOffsetX) ? 0f : Math.Clamp(LeftPadOffsetX, -220f, 260f);
        LeftPadOffsetY = float.IsNaN(LeftPadOffsetY) ? 0f : Math.Clamp(LeftPadOffsetY, -260f, 120f);
        RightPadOffsetX = float.IsNaN(RightPadOffsetX) ? 0f : Math.Clamp(RightPadOffsetX, -260f, 220f);
        RightPadOffsetY = float.IsNaN(RightPadOffsetY) ? 0f : Math.Clamp(RightPadOffsetY, -260f, 120f);
        OpponentOffsetX = float.IsNaN(OpponentOffsetX) ? 0f : Math.Clamp(OpponentOffsetX, -340f, 120f);
        OpponentOffsetY = float.IsNaN(OpponentOffsetY) ? 0f : Math.Clamp(OpponentOffsetY, -60f, 320f);
        OpponentScale = float.IsNaN(OpponentScale) ? 1.0f : Math.Clamp(OpponentScale, 0.75f, 1.35f);
        TopLeftOffsetX = float.IsNaN(TopLeftOffsetX) ? 0f : Math.Clamp(TopLeftOffsetX, -40f, 260f);
        TopLeftOffsetY = float.IsNaN(TopLeftOffsetY) ? 0f : Math.Clamp(TopLeftOffsetY, -40f, 240f);
        if (string.IsNullOrWhiteSpace(PlayerName))
        {
            PlayerName = "Player";
        }
        else if (PlayerName.Length > 16)
        {
            PlayerName = PlayerName[..16];
        }
    }
}

public sealed class RecordsData
{
    public int MarathonBestScore { get; set; }
    public int MarathonBestLines { get; set; }
    public int MarathonBestLevel { get; set; } = 1;
    public int MarathonTotalTSpins { get; set; }
    public double MarathonBestPps { get; set; }
    public int SprintBestTimeMs { get; set; }
    public double SprintBestPps { get; set; }
    public int TSpinPracticeClearedCount { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SettingsData))]
[JsonSerializable(typeof(RecordsData))]
internal partial class TetrisJsonContext : JsonSerializerContext
{
}
