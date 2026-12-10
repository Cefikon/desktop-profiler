namespace DesktopProfiler;

/// <summary>Public=true: ligger på det fælles skrivebord. Key er stabil nøgle i konfigurationen.</summary>
public record DeskItem(string FileName, string Display, bool IsDir, FileAttributes Attrs, bool Public = false)
{
    public string Key => Public ? "public:" + FileName : FileName;
    public override string ToString() => Public ? FileName + L.T("  (fælles)", "  (shared)") : FileName;
}

public static class Switcher
{
    const FileAttributes HS = FileAttributes.Hidden | FileAttributes.System;
    public static string DesktopPath => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static List<DeskItem> Enumerate()
    {
        var hideExt = Rules.HideFileExt();
        var opt = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true };
        var list = new List<DeskItem>();
        foreach (var (dir, isPublic) in new[] { (DesktopPath, false), (PublicHelper.PublicDesktop, true) })
        {
            if (!Directory.Exists(dir)) continue;
            list.AddRange(new DirectoryInfo(dir).EnumerateFileSystemInfos("*", opt).Select(e =>
            {
                var d = (e.Attributes & FileAttributes.Directory) != 0;
                return new DeskItem(e.Name, Rules.DisplayName(e.Name, d, hideExt), d, e.Attributes, isPublic);
            }));
        }
        return list;
    }

    /// <summary>Seneste advarsel fra baggrundsdelen (fx manglende billedfil), til visning i tray.</summary>
    public static string? LastWarning { get; private set; }

    public static void Apply(Config cfg, Profile target) { LastWarning = null; Run(cfg, target); }
    public static void ShowAll(Config cfg) => Run(cfg, null);

    static void Run(Config cfg, Profile? target)
    {
        Wallpaper.AdoptManualChange(cfg, cfg.Profiles.FirstOrDefault(p => p.Name == cfg.ActiveProfile)); // manuelt skiftet baggrund bevares
        var items = Enumerate();
        RecordOriginals(cfg, items);
        CapturePositions(cfg);

        var visible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pub = new List<(DeskItem it, bool hide)>();

        foreach (var it in items.Where(i => Rules.IsManaged(cfg, i.Key, i.Attrs)))
        {
            var hide = target != null && !Rules.IsVisible(target, it.Key);
            if (it.Public) { pub.Add((it, hide)); continue; }
            SetHidden(cfg, it, hide);
            (hide ? hidden : visible).Add(it.Display);
        }

        // fælles skrivebord: kun hvis noget skal ændres, og kun via den forhøjede hjælper
        var changes = pub.Where(p => Differs(cfg, p.it, p.hide)).ToList();
        bool pubOk = true;
        if (changes.Count > 0)
        {
            pubOk = PublicHelper.Run(changes.Select(c => new PublicHelper.Req(c.it.FileName, c.hide, cfg.OrigAttrs[c.it.Key])).ToList());
            if (!pubOk) ConfigStore.Log($"Fælles skrivebord: {changes.Count} element(er) IKKE ændret (hjælper ikke installeret eller fejlet).");
            else DesktopList.NotifyDesktopChanged(PublicHelper.PublicDesktop);
        }
        // ændrede (og lykkedes) fælles-elementer indgår i forventningen; uændrede er allerede i rette tilstand
        foreach (var (it, hide) in pub)
        {
            var changed = changes.Any(c => c.it.Key == it.Key);
            if (changed && !pubOk) continue;
            (hide ? hidden : visible).Add(it.Display);
        }
        hidden.ExceptWith(visible);

        Settle(visible, hidden);
        RestorePositions(cfg, target?.Name);
        cfg.ActiveProfile = target?.Name;
        ConfigStore.Save(cfg);
        if (target != null && Wallpaper.Apply(cfg, target) is { } wallWarn) LastWarning = wallWarn;
        ConfigStore.Save(cfg);
        ConfigStore.Log($"Profil '{target?.Name ?? "(vis alt)"}': {visible.Count} synlige, {hidden.Count} skjulte"
            + (pubOk ? "." : L.T(" — fælles skrivebord ikke styret.", " — shared desktop not managed.")));
    }

    static bool Differs(Config cfg, DeskItem it, bool hide)
    {
        var orig = (FileAttributes)cfg.OrigAttrs[it.Key] & HS;
        var isHs = (it.Attrs & HS) == HS;
        return hide ? !isHs : (it.Attrs & HS) != orig;
    }

    static void RecordOriginals(Config cfg, List<DeskItem> items)
    {
        foreach (var it in items)
            if (!cfg.OrigAttrs.ContainsKey(it.Key))
                cfg.OrigAttrs[it.Key] = (int)it.Attrs;
        ConfigStore.Save(cfg); // oprindelige attributter gemmes FØR første ændring
    }

    static void SetHidden(Config cfg, DeskItem it, bool hide)
    {
        var path = Path.Combine(DesktopPath, it.FileName);
        var orig = (FileAttributes)cfg.OrigAttrs[it.Key] & HS;
        var cur = File.GetAttributes(path);
        var want = (cur & ~HS) | (hide ? HS : orig);
        if (want != cur) File.SetAttributes(path, want);
    }

    /// <summary>Venter til skrivebordet viser præcis de forventede elementer.</summary>
    static void Settle(HashSet<string> visible, HashSet<string> hidden)
    {
        DesktopList.NotifyDesktopChanged(DesktopPath);
        for (int i = 0; i < 40; i++)
        {
            Thread.Sleep(150);
            var names = DesktopList.Snapshot().Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (visible.All(names.Contains) && !hidden.Any(names.Contains)) return;
            if (i == 8) DesktopList.NotifyFullRefresh(); // reserve hvis UPDATEDIR ikke slog igennem
        }
        ConfigStore.Log("ADVARSEL: skrivebordet nåede ikke den forventede tilstand inden 6 s.");
    }

    public static void CapturePositions(Config cfg)
    {
        var snap = DesktopList.Snapshot();
        var map = snap.GroupBy(s => s.Name).ToDictionary(g => g.Key, g => new[] { g.First().X, g.First().Y });
        if (cfg.ActiveProfile is { } a) cfg.Positions[a] = new Dictionary<string, int[]>(map);
        if (!cfg.Positions.TryGetValue("*", out var global)) cfg.Positions["*"] = global = new();
        foreach (var kv in map) global[kv.Key] = kv.Value;
    }

    static void RestorePositions(Config cfg, string? profile)
    {
        cfg.Positions.TryGetValue("*", out var global);
        Dictionary<string, int[]>? own = null;
        if (profile != null) cfg.Positions.TryGetValue(profile, out own);
        var snap = DesktopList.Snapshot();
        for (int i = 0; i < snap.Count; i++)
        {
            int[]? p = null;
            if (own != null) own.TryGetValue(snap[i].Name, out p);
            if (p == null && global != null) global.TryGetValue(snap[i].Name, out p);
            if (p != null && (p[0] != snap[i].X || p[1] != snap[i].Y)) DesktopList.SetPosition(i, p[0], p[1]);
        }
    }
}
