using System.Runtime.InteropServices;
using System.Text;

namespace DesktopProfiler;

public record IconPos(string Name, int X, int Y);

/// <summary>Læser og sætter ikonpositioner i skrivebordets SysListView32 (Explorer-processen).</summary>
public static class DesktopList
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string? t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string? t);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr a, uint s, uint t, uint pr);
    [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr p, IntPtr a, uint s, uint t);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr p, IntPtr a, byte[] b, int s, out IntPtr r);
    [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr p, IntPtr a, byte[] b, int s, out IntPtr r);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);

    static IntPtr FindListView()
    {
        var prog = FindWindow("Progman", null);
        var def = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (def == IntPtr.Zero)
        {
            var found = IntPtr.Zero;
            EnumWindows((h, _) =>
            {
                var d = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (d != IntPtr.Zero) { found = d; return false; }
                return true;
            }, IntPtr.Zero);
            def = found;
        }
        var lv = FindWindowEx(def, IntPtr.Zero, "SysListView32", null);
        if (lv == IntPtr.Zero) throw new InvalidOperationException(L.T("Skrivebordets listview ikke fundet.", "The desktop list view was not found."));
        return lv;
    }

    public static List<IconPos> Snapshot()
    {
        var res = new List<IconPos>();
        var lv = FindListView();
        GetWindowThreadProcessId(lv, out var pid);
        var proc = OpenProcess(0x0008 | 0x0010 | 0x0020 | 0x0400, false, pid); // VM_OPERATION|READ|WRITE|QUERY
        if (proc == IntPtr.Zero) throw new InvalidOperationException(L.T("Kan ikke åbne Explorer-processen.", "Cannot open the Explorer process."));
        var mem = VirtualAllocEx(proc, IntPtr.Zero, 4096, 0x1000 | 0x2000, 4);
        try
        {
            var count = (int)SendMessage(lv, 0x1004, IntPtr.Zero, IntPtr.Zero); // LVM_GETITEMCOUNT
            for (int i = 0; i < count; i++)
            {
                SendMessage(lv, 0x1010, i, mem); // LVM_GETITEMPOSITION
                var pt = new byte[8];
                ReadProcessMemory(proc, mem, pt, 8, out _);
                int x = BitConverter.ToInt32(pt, 0), y = BitConverter.ToInt32(pt, 4);

                var lvi = new byte[88];                       // LVITEMW (x64)
                BitConverter.GetBytes(1).CopyTo(lvi, 0);      // mask = LVIF_TEXT
                BitConverter.GetBytes(i).CopyTo(lvi, 4);      // iItem
                BitConverter.GetBytes(mem.ToInt64() + 256).CopyTo(lvi, 24); // pszText
                BitConverter.GetBytes(260).CopyTo(lvi, 32);   // cchTextMax
                WriteProcessMemory(proc, (IntPtr)(mem.ToInt64() + 64), lvi, lvi.Length, out _);
                SendMessage(lv, 0x104B, IntPtr.Zero, (IntPtr)(mem.ToInt64() + 64)); // LVM_GETITEMW
                var tx = new byte[520];
                ReadProcessMemory(proc, (IntPtr)(mem.ToInt64() + 256), tx, tx.Length, out _);
                var name = Encoding.Unicode.GetString(tx);
                var z = name.IndexOf('\0'); if (z >= 0) name = name[..z];
                res.Add(new IconPos(name, x, y));
            }
        }
        finally
        {
            VirtualFreeEx(proc, mem, 0, 0x8000);
            CloseHandle(proc);
        }
        return res;
    }

    public static void SetPosition(int index, int x, int y) =>
        SendMessage(FindListView(), 0x100F, index, (IntPtr)((y << 16) | (x & 0xFFFF))); // LVM_SETITEMPOSITION

    public static void NotifyDesktopChanged(string desktopPath)
    {
        var p = Marshal.StringToHGlobalUni(desktopPath);
        try { SHChangeNotify(0x00001000, 0x0005, p, IntPtr.Zero); } // SHCNE_UPDATEDIR, SHCNF_PATHW
        finally { Marshal.FreeHGlobal(p); }
    }

    public static void NotifyFullRefresh() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // ASSOCCHANGED
}
