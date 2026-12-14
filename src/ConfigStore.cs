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
        var cfg = JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath), Opt) ?? Config.CreateDefault();
        var m1 = MigrateAltGrHotkeys(cfg);
        var m2 = MigrateBrandedWallpaper(cfg);
        if (m1 || m2) Save(cfg);
        return cfg;
    }

    /// <summary>Logobaggrunden er fjernet som valg; profiler, der brugte den, beholder i stedet den aktuelle Windows-baggrund.</summary>
    public static bool MigrateBrandedWallpaper(Config cfg)
    {
        bool changed = false;
        foreach (var p in cfg.Profiles)
            if (p.Wallpaper.Mode == WallMode.Branded) { p.Wallpaper.Mode = WallMode.Keep; changed = true; }
        return changed;
    }

    /// <summary>Ctrl+Alt+cifferN er det samme som AltGr+cifferN og blokerer fx @ og € på mange tastaturer. Flyttes til Ctrl+Alt+F-tast.</summary>
    public static bool MigrateAltGrHotkeys(Config cfg)
    {
        bool changed = false;
        foreach (var p in cfg.Profiles)
        {
            var m = System.Text.RegularExpressions.Regex.Match(p.Hotkey ?? "", @"^Ctrl\+Alt\+([0-9])$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) continue;
            int n = m.Groups[1].Value == "0" ? 10 : int.Parse(m.Groups[1].Value);
            p.Hotkey = "Ctrl+Alt+F" + n; changed = true;
        }
        return changed;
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
