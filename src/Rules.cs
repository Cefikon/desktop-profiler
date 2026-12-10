using Microsoft.Win32;

namespace DesktopProfiler;

public static class Rules
{
    static readonly string[] AlwaysHiddenExt = { ".lnk", ".url", ".appref-ms" };

    public static bool HideFileExt()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
        return (k?.GetValue("HideFileExt") as int? ?? 0) == 1;
    }

    /// <summary>Navnet som skrivebordets listview viser.</summary>
    public static string DisplayName(string fileName, bool isDir, bool hideExt)
    {
        if (isDir) return fileName;
        var ext = Path.GetExtension(fileName);
        if (ext.Length == 0) return fileName;
        if (hideExt || AlwaysHiddenExt.Contains(ext, StringComparer.OrdinalIgnoreCase))
            return Path.GetFileNameWithoutExtension(fileName);
        return fileName;
    }

    public static bool IsVisible(Profile p, string fileName) =>
        p.ShowAll || p.Visible.Contains(fileName, StringComparer.OrdinalIgnoreCase);

    const FileAttributes HS = FileAttributes.Hidden | FileAttributes.System;

    /// <summary>Elementer der allerede er Skjult+System (fx desktop.ini) røres aldrig.</summary>
    public static bool IsManaged(Config cfg, string fileName, FileAttributes current)
    {
        if (cfg.OrigAttrs.TryGetValue(fileName, out var orig))
            return ((FileAttributes)orig & HS) != HS;
        return (current & HS) != HS;
    }

    public static bool TryParseHotkey(string s, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        var parts = s.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        foreach (var m in parts[..^1])
        {
            switch (m.ToLowerInvariant())
            {
                case "ctrl": mods |= 0x2; break;
                case "alt": mods |= 0x1; break;
                case "shift": mods |= 0x4; break;
                case "win": mods |= 0x8; break;
                default: return false;
            }
        }
        if (mods == 0) return false;
        var key = parts[^1].ToUpperInvariant();
        if (key.Length == 1 && (char.IsAsciiLetterOrDigit(key[0]))) { vk = key[0]; return true; }
        if (key.Length is 2 or 3 && key[0] == 'F' && int.TryParse(key[1..], out var n) && n is >= 1 and <= 12)
        { vk = (uint)(0x70 + n - 1); return true; }
        return false;
    }
}
