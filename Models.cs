namespace FocusNudge;

public sealed class AppSettings
{
    public List<string> Tasks { get; set; } = new();
    public int IdleSeconds { get; set; } = 90;
    public int CooldownMinutes { get; set; } = 5;
    public int MaxPerHour { get; set; } = 6;
    public bool RemindOnIdle { get; set; } = true;
    public bool RemindOnFullscreen { get; set; } = true;
    public string Theme { get; set; } = "Midnight";
    public string Accent { get; set; } = "Purple";
    public string ReminderStyle { get; set; } = "Modern";
    public string ReminderPosition { get; set; } = "Bottom right";
    public int ReminderDuration { get; set; } = 8;
    public int ReminderFontSize { get; set; } = 17;
    public bool ReminderSound { get; set; } = false;
}

internal static class SettingsStore
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NudgeBot");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");
    public static AppSettings Load()
    {
        try { if (File.Exists(FilePath)) return System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new();
    }
    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, System.Text.Json.JsonSerializer.Serialize(settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}
