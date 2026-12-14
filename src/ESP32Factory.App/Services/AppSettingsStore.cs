using System.IO;
using System.Text.Json;
using ESP32Factory.Core.Models;
using ESP32Factory.Core.Services;

namespace ESP32Factory.App.Services;

public sealed record AppSettings(
    string BoardId,
    int FlashSizeMb,
    string Layout,
    string? ComPort,
    string? SketchDirectory,
    string? BinPath);

public static class AppSettingsStore
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ESP32Factory", "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static AppSettings Load()
    {
        if (!File.Exists(SettingsPath))
            return Defaults();

        try
        {
            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? Defaults();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Defaults();
        }
    }

    public static void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = SettingsPath + ".tmp";
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }

    private static AppSettings Defaults() =>
        new(BoardCatalog.All[0].Id, 4, "Basic", null, null, null);
}
