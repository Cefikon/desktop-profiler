using System.Text.Json.Serialization;

namespace DesktopProfiler;

/// <summary>Hvad en profil gør ved skrivebordsbaggrunden.</summary>
public enum WallMode { Branded = 0, Image = 1, Color = 2, Keep = 3 }

/// <summary>Talværdierne er identiske med Windows' DESKTOP_WALLPAPER_POSITION.</summary>
public enum FitMode { Center = 0, Tile = 1, Stretch = 2, Fit = 3, Fill = 4, Span = 5 }

public class WallpaperSettings
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public WallMode Mode { get; set; } = WallMode.Branded;
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public FitMode Fit { get; set; } = FitMode.Fill;
    /// <summary>Ensfarvet baggrund som 0xRRGGBB.</summary>
    public int Color { get; set; } = 0x111318;
    public bool SameOnAll { get; set; } = true;
    /// <summary>Filnavn (ikke sti) i data\backgrounds\{profil-id}\ — billedet er kopieret hertil.</summary>
    public string? Image { get; set; }
    /// <summary>Skærmens enhedssti → filnavn, når skærmene har hver sin baggrund.</summary>
    public Dictionary<string, string> MonitorImages { get; set; } = new();
}

public class Profile
{
    /// <summary>Stabil nøgle (omdøbning ændrer den ikke). Ældre profiler får et id ved første indlæsning.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Hotkey { get; set; } = "Ctrl+Alt+F1";
    /// <summary>true = alle elementer synlige (også nye). false = kun dem i Visible.</summary>
    public bool ShowAll { get; set; }
    /// <summary>Nøgler til elementer ("filnavn" eller "public:filnavn").</summary>
    public List<string> Visible { get; set; } = new();
    public WallpaperSettings Wallpaper { get; set; } = new();
}

public class Config
{
    /// <summary>Valgfri egen logofil. Tom = det indbyggede Cefikon-logo.</summary>
    public string LogoPath { get; set; } = "";
    public List<Profile> Profiles { get; set; } = new();
    public string? ActiveProfile { get; set; }
    /// <summary>Én genvej, der skifter til næste profil (rundt). Tom = ingen.</summary>
    public string CycleHotkey { get; set; } = "Ctrl+Alt+Shift+P";
    /// <summary>Profilnavnet lægges ind nederst til højre i baggrunden (over uret), uanset baggrundstype.</summary>
    public bool ShowProfileLabel { get; set; } = true;
    /// <summary>Gem en baggrund, jeg selv har skiftet i Windows, på den aktive profil, før næste profilskift.</summary>
    public bool AdoptManualWallpaper { get; set; } = true;
    /// <summary>Skærmens enhedssti → den baggrundsfil programmet sidst satte (bruges til at opdage manuelle skift).</summary>
    public Dictionary<string, string> LastApplied { get; set; } = new();
    /// <summary>Filnavn/nøgle → oprindelige attributter (før værktøjet rørte dem).</summary>
    public Dictionary<string, int> OrigAttrs { get; set; } = new();
    /// <summary>Profilnavn ("*" = seneste kendte globalt) → visningsnavn → [x,y].</summary>
    public Dictionary<string, Dictionary<string, int[]>> Positions { get; set; } = new();
    public string? OriginalWallpaper { get; set; }

    public static Config CreateDefault() => new()
    {
        Profiles =
        {
            new Profile { Name = L.T("Arbejde", "Work"), Hotkey = "Ctrl+Alt+F1", ShowAll = true, Wallpaper = { Mode = WallMode.Keep } },
            new Profile { Name = L.T("Møde", "Meeting"), Hotkey = "Ctrl+Alt+F2", Wallpaper = { Mode = WallMode.Keep } },
        }
    };
}
