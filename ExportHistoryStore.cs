using System.Text.Json;

namespace LogViewer;

internal sealed class ExportHistorySettings
{
    public List<string> HistorySources { get; set; } = new();
    public bool OnlyLastSourceTag { get; set; }
}

internal static class ExportHistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static string SettingsPath => Path.Combine(
        AppContext.BaseDirectory,
        "export-history.json");

    public static ExportHistorySettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new ExportHistorySettings();

            string json = File.ReadAllText(SettingsPath);
            ExportHistorySettings? settings =
                JsonSerializer.Deserialize<ExportHistorySettings>(json);

            settings ??= new ExportHistorySettings();
            settings.HistorySources = settings.HistorySources
                .Where(source => !string.IsNullOrWhiteSpace(source))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            return settings;
        }
        catch
        {
            // A corrupted or inaccessible settings file must not prevent the application from starting.
            return new ExportHistorySettings();
        }
    }

    public static void Save(ExportHistorySettings settings)
    {
        string directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);

        string json = JsonSerializer.Serialize(settings, JsonOptions);
        string temporaryPath = SettingsPath + ".tmp";

        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }
}
