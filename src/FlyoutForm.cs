using System.Runtime.InteropServices;

namespace DesktopProfiler;

/// <summary>Lille flyout ved uret: klik på en profil skifter med det samme. Lukker når den mister fokus.</summary>
public sealed class FlyoutForm : Form
{
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);

    static readonly Color Dark = Color.FromArgb(0x11, 0x13, 0x18), Panel2 = Color.FromArgb(0x1a, 0x1d, 0x24),
        Hover = Color.FromArgb(0x22, 0x26, 0x2f), Gold = Color.FromArgb(0xc8, 0xa9, 0x6e),
        Light = Color.FromArgb(0xf5, 0xf5, 0xf0), Muted = Color.FromArgb(0x8a, 0x8f, 0x9a);

    readonly TrayApp _app;
    DateTime _hiddenAt = DateTime.MinValue;

    public FlyoutForm(TrayApp app)
    {
        _app = app;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Dark; Width = 300; DoubleBuffered = true;
        Deactivate += (_, _) => HideFlyout();
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) HideFlyout(); };
    }

    protected override bool ShowWithoutActivation => false;

    void HideFlyout() { if (Visible) { _hiddenAt = DateTime.UtcNow; Hide(); } }

    public void Toggle()
    {
        // klik på tray-ikonet får først flyouten til at miste fokus; ignorér genåbning i samme øjeblik
        if (Visible || (DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 350) { HideFlyout(); return; }
        Rebuild();
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);
        Show(); Activate();
    }

    public void Snap(string path)
    {
        Rebuild(); Location = new Point(-4000, -4000); Show(); Application.DoEvents();
        using var bmp = new Bitmap(Width, Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        Hide();
    }

    void Rebuild()
    {
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList()) { Controls.Remove(c); c.Dispose(); }
        int y = 10;
        Add(new Header("DESKTOP PROFILER", _app.Cfg.ActiveProfile is { } a ? L.T("Aktiv: ", "Active: ") + a : L.T("Alt vist", "All shown")), ref y);
        foreach (var p in _app.Cfg.Profiles)
        {
            var prof = p;
            Add(new Row(p.Name, p.Hotkey.Replace("Ctrl", "Ctrl").Replace("+", " + "), 46, p.Name == _app.Cfg.ActiveProfile, true,
                () => { HideFlyout(); _app.Switch(prof); }), ref y);
        }
        Add(new Sep(), ref y);
        Add(new Row(L.T("Vis alt (nulstil)", "Show all (reset)"), "", 34, false, false, () => { HideFlyout(); _app.ShowAllAction(); }), ref y);
        Add(new Row(L.T("Rediger profiler…", "Edit profiles…"), "", 34, false, false, () => { HideFlyout(); _app.Edit(); }), ref y);
        Add(new Row(L.T("Gem ikonplacering", "Save icon positions"), "", 34, false, false, () => { HideFlyout(); _app.SavePositions(); }), ref y);
        if (!PublicHelper.IsInstalled())
            Add(new Row(L.T("Installér fælles-hjælper…", "Install shared-desktop helper…"), "admin", 34, false, false, () => { HideFlyout(); _app.InstallHelper(); }), ref y);
        else if (PublicHelper.LastRunFailed)
            Add(new Row(L.T("Reparér fælles-hjælper…", "Repair shared-desktop helper…"), "admin", 34, false, false, () => { HideFlyout(); _app.InstallHelper(); }), ref y);
        var auto = TrayApp.AutostartOn();
        Add(new Row(L.T("Start ved login", "Start at login"), auto ? L.T("✓ til", "✓ on") : L.T("fra", "off"), 34, false, false, () => { TrayApp.SetAutostart(!TrayApp.AutostartOn()); Rebuild(); }), ref y);
        Add(new Row(L.T("Afslut", "Quit"), "", 34, false, false, () => { HideFlyout(); _app.Quit(); }), ref y);
        Height = y + 10;
        Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, Width, Height, 14, 14));
        ResumeLayout();
    }

    void Add(Control c, ref int y) { c.Location = new Point(10, y); c.Width = Width - 20; Controls.Add(c); y += c.Height; }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var pen = new Pen(Hover, 2);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    sealed class Header : Control
    {
        readonly string _a, _b;
        public Header(string a, string b) { _a = a; _b = b; Height = 40; DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            using var f1 = new Font("Segoe UI Semibold", 9f); using var f2 = new Font("Segoe UI", 9f);
            using var g = new SolidBrush(Gold); using var m = new SolidBrush(Muted);
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            e.Graphics.DrawString(_a, f1, g, 6, 8);
            var s = e.Graphics.MeasureString(_b, f2);
            e.Graphics.DrawString(_b, f2, m, Width - s.Width - 6, 8);
        }
    }

    sealed class Sep : Control
    {
        public Sep() { Height = 14; }
        protected override void OnPaint(PaintEventArgs e) { using var p = new Pen(Hover); e.Graphics.DrawLine(p, 4, 7, Width - 4, 7); }
    }

    sealed class Row : Control
    {
        readonly string _text, _right; readonly bool _active, _big; readonly Action _click; bool _hover;
        public Row(string text, string right, int h, bool active, bool big, Action click)
        { _text = text; _right = right; _active = active; _big = big; _click = click; Height = h; DoubleBuffered = true; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) _click(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? Dark);
            using (var bg = new SolidBrush(_hover ? Hover : (_active ? Panel2 : Dark)))
                g.FillRectangle(bg, 0, 1, Width, Height - 2);
            if (_active) { using var bar = new SolidBrush(Gold); g.FillRectangle(bar, 0, 6, 3, Height - 12); }
            using var f = new Font("Segoe UI", _big ? 11f : 9.5f, _active ? FontStyle.Bold : FontStyle.Regular);
            using var f2 = new Font("Segoe UI", 8.5f);
            using var tb = new SolidBrush(_active ? Gold : (_big ? Light : Color.FromArgb(0xc4, 0xc9, 0xd4)));
            using var mb = new SolidBrush(Muted);
            var sz = g.MeasureString(_text, f);
            g.DrawString(_text, f, tb, 14, (Height - sz.Height) / 2);
            if (_right.Length > 0)
            {
                var s2 = g.MeasureString(_right, f2);
                g.DrawString(_right, f2, mb, Width - s2.Width - 10, (Height - s2.Height) / 2);
            }
        }
    }
}
