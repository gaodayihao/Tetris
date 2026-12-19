using System.Text.Json;
using GodotFileAccess = global::Godot.FileAccess;

namespace Tetris.Godot.Persistence;

public static class SettingsStore
{
    private const string FilePath = "user://settings.json";

    public static SettingsData Load()
    {
        try
        {
            if (!GodotFileAccess.FileExists(FilePath))
            {
                return new SettingsData();
            }

            using var file = GodotFileAccess.Open(FilePath, GodotFileAccess.ModeFlags.Read);
            if (file is null)
            {
                return new SettingsData();
            }

            var json = file.GetAsText();
            var data = JsonSerializer.Deserialize(json, TetrisJsonContext.Default.SettingsData) ?? new SettingsData();
            data.Clamp();
            return data;
        }
        catch
        {
            return new SettingsData();
        }
    }

    public static void Save(SettingsData data)
    {
        try
        {
            data.Clamp();
            var json = JsonSerializer.Serialize(data, TetrisJsonContext.Default.SettingsData);
            using var file = GodotFileAccess.Open(FilePath, GodotFileAccess.ModeFlags.Write);
            file?.StoreString(json);
        }
        catch (Exception ex)
        {
            global::Godot.GD.PushWarning($"Failed to save settings: {ex.Message}");
        }
    }
}

public static class RecordsStore
{
    private const string FilePath = "user://records.json";

    public static RecordsData Load()
    {
        try
        {
            if (!GodotFileAccess.FileExists(FilePath))
            {
                return new RecordsData();
            }

            using var file = GodotFileAccess.Open(FilePath, GodotFileAccess.ModeFlags.Read);
            if (file is null)
            {
                return new RecordsData();
            }

            var json = file.GetAsText();
            return JsonSerializer.Deserialize(json, TetrisJsonContext.Default.RecordsData) ?? new RecordsData();
        }
        catch
        {
            return new RecordsData();
        }
    }

    public static void Save(RecordsData data)
    {
        try
        {
            var json = JsonSerializer.Serialize(data, TetrisJsonContext.Default.RecordsData);
            using var file = GodotFileAccess.Open(FilePath, GodotFileAccess.ModeFlags.Write);
            file?.StoreString(json);
        }
        catch (Exception ex)
        {
            global::Godot.GD.PushWarning($"Failed to save records: {ex.Message}");
        }
    }
}
