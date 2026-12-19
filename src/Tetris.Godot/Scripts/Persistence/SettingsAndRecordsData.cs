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
    public string PlayerName { get; set; } = "Player";

    public void Clamp()
    {
        DasMs = Math.Clamp(DasMs, 50, 300);
        ArrMs = Math.Clamp(ArrMs, 0, 100);
        SoftDropFactor = SoftDropFactor <= 0 ? 0 : Math.Clamp(SoftDropFactor, 5, 40);
        BgmVolume = Math.Clamp(BgmVolume, 0f, 1f);
        SfxVolume = Math.Clamp(SfxVolume, 0f, 1f);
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
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SettingsData))]
[JsonSerializable(typeof(RecordsData))]
internal partial class TetrisJsonContext : JsonSerializerContext
{
}
