using Microsoft.Win32;

namespace DesktopProfiler;

public class TrayApp : ApplicationContext
{
    public Config Cfg { get; }
    readonly NotifyIcon _tray;
    readonly HotkeyWindow _hk = new();
    readonly FlyoutForm _flyout;
    readonly ProfileLabel _label = new();
    readonly Control _ui = new();
    bool _busy;

    public TrayApp(Config cfg, bool preview = false)
    {
        Cfg = cfg;
        _flyout = new FlyoutForm(this);
        _tray = new NotifyIcon { Icon = MakeIcon(), Visible = true, Text = "Desktop Profiler" };
        _tray.ContextMenuStrip = new ContextMenuStrip();
        _tray.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) _flyout.Toggle(); };
        _hk.Pressed += id => { if (id == CycleId) SwitchNext(); else if (id >= 0 && id < Cfg.Profiles.Count) Switch(Cfg.Profiles[id]); };
        if (!preview) RegisterHotkeys();
        UpdateTooltip();
        _ = _ui.Handle;
        if (!preview) RefreshLabel();
    }

    /// <summary>Viser/skjuler profilnavnet nederst til højre (kan kaldes fra enhver tråd).</summary>
    public void RefreshLabel()
    {
        void Do() => _label.Update(Cfg.ShowProfileLabel ? Cfg.ActiveProfile : null);
        if (_ui.IsHandleCreated && _ui.InvokeRequired) _ui.BeginInvoke(Do); else Do();
    }

    public void SnapFlyout(string path) => _flyout.Snap(path);

    const int CycleId = 1000;

    /// <summary>Skifter til næste profil (rundt). Ingen aktiv profil → første.</summary>
    public void SwitchNext()
    {
        if (Cfg.Profiles.Count == 0) return;
        int cur = Cfg.Profiles.FindIndex(x => x.Name == Cfg.ActiveProfile);
        Switch(Cfg.Profiles[(cur + 1) % Cfg.Profiles.Count]);
    }

    void RegisterHotkeys()
    {
        _hk.UnregisterAll();
        var failed = new List<string>();
        if (!string.IsNullOrWhiteSpace(Cfg.CycleHotkey) && (!Rules.TryParseHotkey(Cfg.CycleHotkey, out var cm, out var cv) || !_hk.Register(CycleId, cm, cv)))
            failed.Add(L.T("Skift-genvej", "Switch hotkey") + $" ({Cfg.CycleHotkey})");
        for (int i = 0; i < Cfg.Profiles.Count; i++)
        {
            var p = Cfg.Profiles[i];
            if (string.IsNullOrWhiteSpace(p.Hotkey)) continue;
            if (!Rules.TryParseHotkey(p.Hotkey, out var mods, out var vk) || !_hk.Register(i, mods, vk))
                failed.Add($"{p.Name} ({p.Hotkey})");
        }
        if (failed.Count > 0)
            _tray.ShowBalloonTip(5000, L.T("Genvejstast ikke registreret", "Hotkey not registered"), string.Join(", ", failed) + L.T(" er ugyldig eller optaget.", " is invalid or already in use."), ToolTipIcon.Warning);
    }

    void BuildMenu()
    {
        var m = _tray.ContextMenuStrip!;
        m.Items.Clear();
        foreach (var p in Cfg.Profiles)
        {
            var item = new ToolStripMenuItem($"{p.Name}\t{p.Hotkey}") { Checked = p.Name == Cfg.ActiveProfile };
            item.Click += (_, _) => Switch(p);
            m.Items.Add(item);
        }
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(L.T("Vælg profil (flyout)", "Choose profile (flyout)"), null, (_, _) => _flyout.Toggle());
        m.Items.Add(L.T("Rediger profiler…", "Edit profiles…"), null, (_, _) => Edit());
        m.Items.Add(L.T("Gendan oprindelig baggrund", "Restore original wallpaper"), null, (_, _) => Wallpaper.RestoreOriginal(Cfg));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(L.T("Afslut", "Quit"), null, (_, _) => Quit());
    }

    // ---- handlinger, som flyout og menu deler ----
    public void Switch(Profile p) => Run(() => Switcher.Apply(Cfg, p), $"{L.T("Profil", "Profile")}: {p.Name}");
    public void ShowAllAction() => Run(() => Switcher.ShowAll(Cfg), L.T("Alle elementer vist.", "All items shown."));
    public void SavePositions() => Run(() => { Switcher.CapturePositions(Cfg); ConfigStore.Save(Cfg); }, L.T("Ikonplacering gemt.", "Icon positions saved."));
    public void InstallHelper() => PublicHelper.Install();

    public void Edit()
    {
        using var f = new EditorForm(Cfg);
        if (f.ShowDialog() == DialogResult.OK) { ConfigStore.Save(Cfg); RegisterHotkeys(); RefreshLabel(); }
    }

    public void Quit() { _label.Dispose(); _tray.Visible = false; _hk.Dispose(); ExitThread(); }

    void Run(Action work, string done)
    {
        if (_busy) return;
        _busy = true;
        Task.Run(() =>
        {
            try { work(); _tray.ShowBalloonTip(1500, "Desktop Profiler", done, ToolTipIcon.Info); }
            catch (Exception ex)
            {
                ConfigStore.Log("FEJL: " + ex);
                _tray.ShowBalloonTip(5000, L.T("Fejl", "Error"), ex.Message, ToolTipIcon.Error);
            }
            finally { _busy = false; UpdateTooltip(); RefreshLabel(); }
        });
    }

    void UpdateTooltip()
    {
        var t = "Desktop Profiler — " + (Cfg.ActiveProfile ?? L.T("alt vist", "all shown"));
        _tray.Text = t.Length > 63 ? t[..63] : t;
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool AutostartOn()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue("DesktopProfiler") is string;
    }
    public static void SetAutostart(bool on)
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true)!;
        if (on) k.SetValue("DesktopProfiler", $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue("DesktopProfiler", false);
    }

    static Icon MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(0x11, 0x13, 0x18));
        using var f = new Font("Arial", 22, FontStyle.Bold, GraphicsUnit.Pixel);
        using var b = new SolidBrush(Color.FromArgb(0xc8, 0xa9, 0x6e));
        g.DrawString("C", f, b, 5, 3);
        return Icon.FromHandle(bmp.GetHicon());
    }
}

public sealed class HotkeyWindow : NativeWindow, IDisposable
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    public event Action<int>? Pressed;
    readonly List<int> _ids = new();

    public HotkeyWindow() => CreateHandle(new CreateParams());
    public bool Register(int id, uint mods, uint vk)
    {
        if (!RegisterHotKey(Handle, id, mods | 0x4000, vk)) return false; // MOD_NOREPEAT
        _ids.Add(id); return true;
    }
    public void UnregisterAll() { foreach (var id in _ids) UnregisterHotKey(Handle, id); _ids.Clear(); }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) Pressed?.Invoke((int)m.WParam);
        base.WndProc(ref m);
    }
    public void Dispose() { UnregisterAll(); DestroyHandle(); }
}
