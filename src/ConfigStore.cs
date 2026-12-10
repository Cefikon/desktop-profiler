using System.Text.Json;

namespace DesktopProfiler;

public static class ConfigStore
{
    public static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    static string FilePath => Path.Combine(DataDir, "config.json");
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };

    public static Config Load()
    {
        Directory.CreateDirectory(DataDir);
        if (!File.Exists(FilePath)) { var c = Config.CreateDefault(); Save(c); return c; }
        return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath), Opt) ?? Config.CreateDefault();
    }

    public static void Save(Config cfg)
    {
        Directory.CreateDirectory(DataDir);
        if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".bak", true);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(cfg, Opt));
        File.Move(tmp, FilePath, true);
    }

    public static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(Path.Combine(DataDir, "log.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
        }
        catch { }
    }
}
