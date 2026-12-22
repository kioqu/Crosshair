using System.IO;
using System.Text.Json;
using Crosshair.Models;

namespace Crosshair.Services;

public sealed class AppSettings
{
    public CrosshairStyle Crosshair { get; set; } = CrosshairCatalog.CreateDefaultStyle();

    public bool Visible { get; set; } = true;

    public string ToggleKey { get; set; } = "Insert";

    public string PresetId { get; set; } = CrosshairCatalog.DefaultPreset.Id;
}

public static class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Crosshair");

    private static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Crosshair ??= CrosshairCatalog.CreateDefaultStyle();
                    loaded.Crosshair.Normalize();

                    if (string.IsNullOrWhiteSpace(loaded.ToggleKey) ||
                        HotkeyService.Find(loaded.ToggleKey) is null)
                    {
                        loaded.ToggleKey = "Insert";
                    }

                    loaded.PresetId = CrosshairCatalog.Find(loaded.PresetId).Id;
                    return loaded;
                }
            }
        }
        catch
        {
            // Повреждённый файл настроек не должен мешать запуску — используем значения по умолчанию.
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(settings, JsonOptions);

            // Атомарная запись, чтобы не потерять настройки при внезапном завершении.
            string tempPath = SettingsPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsPath, overwrite: true);
        }
        catch
        {
            // Ошибка записи не должна приводить к падению приложения.
        }
    }
}
