using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopProfiler;

/// <summary>Baggrund pr. profil. Profilnavnet er IKKE en del af baggrunden (se ProfileLabel).</summary>
public static class Wallpaper
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SystemParametersInfo(int action, int param, StringBuilder? sb, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SystemParametersInfo(int action, int param, string path, int flags);

    static readonly Color Dark = Color.FromArgb(0x11, 0x13, 0x18);

    static string GeneratedDir => Path.Combine(ConfigStore.DataDir, "wallpapers");
    static string BgRoot => Path.Combine(ConfigStore.DataDir, "backgrounds");
    public static string ProfileDir(Profile p) => Path.Combine(BgRoot, p.Id);

    public static bool SamePath(string a, string b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Er stien en baggrund, dette program selv har genereret (uanset hvilken kopi af programmet)?</summary>
    public static bool IsOurs(string path) =>
        Regex.IsMatch(path, @"[\\/]wallpapers[\\/][^\\/]+_\d+x\d+\.png$", RegexOptions.IgnoreCase) ||
        Regex.IsMatch(path, @"[\\/]backgrounds[\\/][0-9a-f]{32}[\\/]", RegexOptions.IgnoreCase);

    // ---------- billedlager (kopier i programmets egen datamappe) ----------

    public static string StoreImage(Profile p, string sourcePath)
    {
        var dir = ProfileDir(p);
        Directory.CreateDirectory(dir);
        if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(sourcePath)), dir, StringComparison.OrdinalIgnoreCase))
            return Path.GetFileName(sourcePath);
        var name = $"bg_{DateTime.Now:yyyyMMddHHmmssfff}{Path.GetExtension(sourcePath).ToLowerInvariant()}";
        File.Copy(sourcePath, Path.Combine(dir, name), true);
        return name;
    }

    public static string? ResolveImage(Profile p, string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;
        var path = Path.Combine(ProfileDir(p), Path.GetFileName(fileName));
        return File.Exists(path) ? path : null;
    }

    public static void Prune(Profile p)
    {
        var dir = ProfileDir(p);
        if (!Directory.Exists(dir)) return;
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (p.Wallpaper.Image != null) keep.Add(p.Wallpaper.Image);
        foreach (var v in p.Wallpaper.MonitorImages.Values) keep.Add(v);
        foreach (var f in Directory.GetFiles(dir))
            if (!keep.Contains(Path.GetFileName(f))) { try { File.Delete(f); } catch { } }
    }

    // ---------- anvend ----------

    /// <summary>Anvender profilens baggrund. Returnerer en advarsel (eller null). Kaster aldrig.</summary>
    public static string? Apply(Config cfg, Profile p)
    {
        var w = p.Wallpaper;
        if (w.Mode == WallMode.Keep) return null;
        RememberOriginal(cfg);
        string? warn = null;
        var applied = new Dictionary<string, string>();
        try
        {
            switch (w.Mode)
            {
                case WallMode.Branded:
                {
                    var b = Screen.PrimaryScreen!.Bounds;
                    var file = RenderBranded(cfg, p.Name, b.Width, b.Height);
                    WallApi.SetAll(file); WallApi.SetFit(FitMode.Fill);
                    foreach (var m in WallApi.Monitors()) applied[m.DevicePath] = file;
                    break;
                }
                case WallMode.Color:
                    WallApi.SetAll(""); WallApi.SetColor(w.Color);
                    foreach (var m in WallApi.Monitors()) applied[m.DevicePath] = "";
                    break;
                case WallMode.Image:
                    warn = ApplyImage(p, applied);
                    break;
            }
            if (applied.Count > 0) cfg.LastApplied = applied;
        }
        catch (Exception ex)
        {
            ConfigStore.Log("Baggrund (" + p.Name + "): " + ex);
            warn = L.T("Baggrunden kunne ikke sættes: ", "The wallpaper could not be set: ") + ex.Message;
        }
        if (warn != null) ConfigStore.Log("Baggrund (" + p.Name + "): " + warn);
        return warn;
    }

    static string? ApplyImage(Profile p, Dictionary<string, string> applied)
    {
        var w = p.Wallpaper;
        var mons = WallApi.Monitors();
        if (mons.Count == 0)
        {
            var f0 = ResolveImage(p, w.Image);
            if (f0 == null) { WallApi.SetAll(""); WallApi.SetColor(w.Color); return L.T("Profilen har intet gyldigt billede — ensfarvet baggrund brugt.", "The profile has no valid image — solid background used."); }
            WallApi.SetAll(f0); WallApi.SetFit(w.Fit);
            return null;
        }
        var missing = new List<string>();
        foreach (var m in mons)
        {
            var name = w.SameOnAll ? w.Image : (w.MonitorImages.TryGetValue(m.DevicePath, out var n) ? n : w.Image);
            var src = ResolveImage(p, name);
            if (src == null)
            {
                // aldrig en tidligere profils baggrund: ensfarvet i stedet
                missing.Add(m.Label);
                var solid = RenderSolid(p, m, w.Color); WallApi.SetMonitor(m.DevicePath, solid); applied[m.DevicePath] = solid; WallApi.SetFit(FitMode.Fill);
                continue;
            }
            WallApi.SetMonitor(m.DevicePath, src); applied[m.DevicePath] = src;
        }
        // Windows fylder omkring billedet (Tilpas/Centrer) med baggrundsfarven: brug billedets egen kantfarve, så en sort kasse ikke ses
        var first = applied.Values.FirstOrDefault(v => v.Length > 0);
        int color = w.Color;
        if (first != null) { try { using var im = Image.FromStream(new MemoryStream(File.ReadAllBytes(first))); var ec = EdgeColor(im); if (ec != null) color = ec.Value.R << 16 | ec.Value.G << 8 | ec.Value.B; } catch { } }
        WallApi.SetColor(color);
        if (missing.Count == 0) WallApi.SetFit(w.Fit);
        return missing.Count > 0
            ? L.T("Profilen har intet gyldigt billede for: ", "The profile has no valid image for: ") + string.Join(", ", missing) + L.T(". Vælg et billede under Rediger profiler → Baggrund.", ". Choose an image under Edit profiles → Wallpaper.")
            : null;
    }

    /// <summary>Ensfarvet billede i skærmens størrelse (bruges når profilens billede mangler).</summary>
    static string RenderSolid(Profile p, MonitorInfo m, int rgb)
    {
        Directory.CreateDirectory(GeneratedDir);
        var path = Path.Combine(GeneratedDir, $"solid_{rgb:x6}_{m.Rect.Width}x{m.Rect.Height}.png");
        using var bmp = new Bitmap(m.Rect.Width, m.Rect.Height);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.FromArgb(rgb >> 16 & 0xFF, rgb >> 8 & 0xFF, rgb & 0xFF));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
    }

    /// <summary>Billedets farve i de fire hjørner, hvis de er ens og dækkende; ellers null.</summary>
    public static Color? EdgeColor(Image img)
    {
        try
        {
            using var bm = new Bitmap(img);
            var cs = new[] { (0, 0), (bm.Width - 1, 0), (0, bm.Height - 1), (bm.Width - 1, bm.Height - 1) }.Select(t => bm.GetPixel(t.Item1, t.Item2)).ToList();
            if (cs.Any(c => c.A < 250)) return null;
            int d = Math.Max(cs.Max(c => c.R) - cs.Min(c => c.R), Math.Max(cs.Max(c => c.G) - cs.Min(c => c.G), cs.Max(c => c.B) - cs.Min(c => c.B)));
            return d > 24 ? null : Color.FromArgb(cs[0].R, cs[0].G, cs[0].B);
        }
        catch { return null; }
    }

    // ---------- manuelt skift i Windows bevares på den aktive profil ----------

    public static bool AdoptManualChange(Config cfg, Profile? active)
    {
        if (!cfg.AdoptManualWallpaper || active == null || active.Wallpaper.Mode == WallMode.Keep) return false;
        try
        {
            var cur = WallApi.CurrentPaths();
            if (cur.Count == 0) return false;
            bool changed = cur.Any(kv =>
                cfg.LastApplied.TryGetValue(kv.Key, out var last) && !SamePath(last, kv.Value)
                && kv.Value.Length > 0 && File.Exists(kv.Value) && !IsOurs(kv.Value));
            if (!changed) return false;

            var w = active.Wallpaper;
            var distinct = cur.Values.Where(v => v.Length > 0 && File.Exists(v) && !IsOurs(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (distinct.Count == 0) return false;
            if (distinct.Count == 1 && cur.Values.All(v => SamePath(v, distinct[0])))
            {
                w.SameOnAll = true; w.MonitorImages.Clear();
                w.Image = StoreImage(active, distinct[0]);
            }
            else
            {
                w.SameOnAll = false; w.MonitorImages.Clear();
                foreach (var kv in cur.Where(k => k.Value.Length > 0 && File.Exists(k.Value) && !IsOurs(k.Value)))
                    w.MonitorImages[kv.Key] = StoreImage(active, kv.Value);
                w.Image ??= w.MonitorImages.Values.FirstOrDefault();
            }
            w.Mode = WallMode.Image;
            w.Fit = WallApi.GetFit();
            Prune(active);
            cfg.LastApplied = cur;
            ConfigStore.Log($"Manuelt skiftet baggrund gemt på profilen '{active.Name}'.");
            return true;
        }
        catch (Exception ex) { ConfigStore.Log("Adopter baggrund: " + ex.Message); return false; }
    }

    public static (string Path, FitMode Fit)? CurrentWindowsImage(string? monitorDevicePath = null)
    {
        try
        {
            var cur = WallApi.CurrentPaths();
            var path = monitorDevicePath != null && cur.TryGetValue(monitorDevicePath, out var p) ? p : cur.Values.FirstOrDefault(v => v.Length > 0);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            return (path, WallApi.GetFit());
        }
        catch { return null; }
    }

    // ---------- original baggrund ----------

    /// <summary>windowsFallback=false: rør intet, hvis den oprindelige baggrund ikke er gemt (bruges ved afinstallation).</summary>
    public static bool RestoreOriginal(Config cfg, bool windowsFallback = true)
    {
        if (!string.IsNullOrEmpty(cfg.OriginalWallpaper) && File.Exists(cfg.OriginalWallpaper) && !IsOurs(cfg.OriginalWallpaper))
        {
            SystemParametersInfo(0x14, 0, cfg.OriginalWallpaper, 0x01 | 0x02);
            return true;
        }
        if (!windowsFallback) return false;
        var win = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows\img0.jpg");
        if (File.Exists(win)) SystemParametersInfo(0x14, 0, win, 0x01 | 0x02);
        return false;
    }

    static void RememberOriginal(Config cfg)
    {
        if (!string.IsNullOrEmpty(cfg.OriginalWallpaper) && !IsOurs(cfg.OriginalWallpaper)) return;
        var sb = new StringBuilder(520);
        SystemParametersInfo(0x73, sb.Capacity, sb, 0);
        var cur = sb.ToString();
        if (cur.Length > 0 && !IsOurs(cur)) cfg.OriginalWallpaper = cur;
    }

    // ---------- Cefikon-baggrund (logo, uden profilnavn) ----------

    static Image LoadLogo(Config cfg)
    {
        if (!string.IsNullOrWhiteSpace(cfg.LogoPath) && File.Exists(cfg.LogoPath))
            return Image.FromStream(new MemoryStream(File.ReadAllBytes(cfg.LogoPath)));
        using var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo-white.png")!;
        using var ms = new MemoryStream(); res.CopyTo(ms);
        return Image.FromStream(new MemoryStream(ms.ToArray()));
    }

    public static string RenderBranded(Config cfg, string profileName, int w, int h)
    {
        Directory.CreateDirectory(GeneratedDir);
        var safe = string.Concat(profileName.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        var path = Path.Combine(GeneratedDir, $"{safe}_{w}x{h}.png");
        using var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Dark);
            using var logo = LoadLogo(cfg);
            float lh = h * 0.38f, lw = lh * logo.Width / logo.Height;
            g.DrawImage(logo, w / 2f - lw / 2f, h * 0.46f - lh / 2f, lw, lh);
        }
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
    }
}
