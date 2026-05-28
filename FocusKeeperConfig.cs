using System.Text.Json;

namespace UnityFocusKeeper;

public sealed class FocusKeeperConfig
{
    public bool Enabled { get; set; } = true;
    public string? TargetProcessName { get; set; } = null;
    public int IntervalMs { get; set; } = 1000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public static string ConfigDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "UnityFocusKeeper");

    public static string ConfigPath => Path.Combine(ConfigDir, "config.json");

    public static FocusKeeperConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new FocusKeeperConfig();
            string json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<FocusKeeperConfig>(json) ?? new FocusKeeperConfig();
        }
        catch
        {
            return new FocusKeeperConfig();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(ConfigDir);
        string json = JsonSerializer.Serialize(this, JsonOptions);
        File.WriteAllText(ConfigPath, json);
    }
}
