using System.Runtime.InteropServices;

namespace DesktopProfiler;

/// <summary>Windows' officielle IDesktopWallpaper (shobjidl_core.h). Kun metoderne frem til GetPosition er deklareret.</summary>
[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopWallpaper
{
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint monitorIndex);
    uint GetMonitorDevicePathCount();
    NativeRect GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId);
    void SetBackgroundColor(uint colorRef);
    uint GetBackgroundColor();
    void SetPosition(int position);
    int GetPosition();
}

[ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
class DesktopWallpaperClass { }

[StructLayout(LayoutKind.Sequential)]
public struct NativeRect { public int Left, Top, Right, Bottom; }

public record MonitorInfo(string DevicePath, string Label, Rectangle Rect);

public static class WallApi
{
    static IDesktopWallpaper Create() => (IDesktopWallpaper)new DesktopWallpaperClass();

    public static uint ToColorRef(int rgb) => (uint)(((rgb >> 16) & 0xFF) | (rgb & 0xFF00) | ((rgb & 0xFF) << 16));
    public static int FromColorRef(uint c) => (int)(((c & 0xFF) << 16) | (c & 0xFF00) | ((c >> 16) & 0xFF));

    public static List<MonitorInfo> Monitors()
    {
        var res = new List<MonitorInfo>();
        try
        {
            var dw = Create();
            var n = dw.GetMonitorDevicePathCount();
            for (uint i = 0; i < n; i++)
            {
                var path = dw.GetMonitorDevicePathAt(i);
                if (string.IsNullOrEmpty(path)) continue; // frakoblet skærm
                NativeRect r;
                try { r = dw.GetMonitorRECT(path); }
                catch (Exception) { continue; } // skærm uden aktuel placering (fx bærbar uden ekstra skærme): spring over
                res.Add(new MonitorInfo(path, $"{L.T("Skærm", "Display")} {res.Count + 1} ({r.Right - r.Left}×{r.Bottom - r.Top})", new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top)));
            }
        }
        catch (Exception ex) { ConfigStore.Log("IDesktopWallpaper (skærme): " + ex.Message); }
        return res;
    }

    /// <summary>Nuværende baggrundsfil pr. skærm (enhedssti → filsti, tom hvis ensfarvet).</summary>
    public static Dictionary<string, string> CurrentPaths()
    {
        var res = new Dictionary<string, string>();
        var dw = Create();
        foreach (var m in Monitors()) res[m.DevicePath] = dw.GetWallpaper(m.DevicePath) ?? "";
        return res;
    }

    public static void SetAll(string path) => Create().SetWallpaper(null, path);
    public static void SetMonitor(string devicePath, string path) => Create().SetWallpaper(devicePath, path);
    public static void SetFit(FitMode fit) => Create().SetPosition((int)fit);
    public static FitMode GetFit() => (FitMode)Create().GetPosition();
    public static void SetColor(int rgb) => Create().SetBackgroundColor(ToColorRef(rgb));
    public static int GetColor() => FromColorRef(Create().GetBackgroundColor());
}
