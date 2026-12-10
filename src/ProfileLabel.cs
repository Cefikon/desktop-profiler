using System.Runtime.InteropServices;

namespace DesktopProfiler;

/// <summary>
/// Profilnavnet som eget lille element nederst til højre på hver skærm (over uret).
/// Uafhængigt af baggrundsbilledet: klik går igennem, vinduet ligger bag alle andre vinduer.
/// </summary>
public sealed class ProfileLabel : IDisposable
{
    readonly List<Form> _forms = new();

    public void Update(string? text, bool onTop = false)
    {
        Clear();
        if (string.IsNullOrWhiteSpace(text)) return;
        foreach (var s in Screen.AllScreens) _forms.Add(Build(s, text));
        foreach (var f in _forms) { f.TopMost = onTop; f.Show(); }
    }

    static Form Build(Screen s, string text)
    {
        int h = s.Bounds.Height;
        float px = Math.Max(14f, h * 0.016f);
        var font = new Font("Arial", px, FontStyle.Bold, GraphicsUnit.Pixel);
        var size = TextRenderer.MeasureText(text, font);
        int padX = (int)(px * 0.7), padY = (int)(px * 0.35);
        int w = size.Width + 2 * padX, hh = size.Height + 2 * padY;
        int margin = (int)(px * 1.2);
        var wa = s.WorkingArea;
        var f = new LabelForm
        {
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            BackColor = Color.FromArgb(0x11, 0x13, 0x18),
            Opacity = 0.78,
            Bounds = new Rectangle(wa.Right - w - margin, wa.Bottom - hh - margin, w, hh),
        };
        var l = new Label
        {
            Text = text, Font = font, ForeColor = Color.FromArgb(0xc8, 0xa9, 0x6e), BackColor = Color.Transparent,
            AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
        };
        f.Controls.Add(l);
        f.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, w + 1, hh + 1, 14, 14));
        return f;
    }

    void Clear()
    {
        foreach (var f in _forms) f.Dispose();
        _forms.Clear();
    }

    public void Dispose() => Clear();

    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);

    sealed class LabelForm : Form
    {
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        static readonly IntPtr HWND_BOTTOM = new(1);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE; return cp; }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!TopMost) SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); // NOSIZE|NOMOVE|NOACTIVATE
        }
    }
}
