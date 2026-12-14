namespace DesktopProfiler;

public class EditorForm : Form
{
    readonly Config _cfg;
    readonly ListBox _profiles = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    readonly TextBox _name = new() { Width = 220 };
    readonly TextBox _hotkey = new() { Width = 220 };
    readonly TextBox _cycle = new() { Width = 220 };
    readonly CheckBox _showAll = new() { Text = L.T("Vis alt (også nye elementer)", "Show all (including new items)"), AutoSize = true };
    readonly CheckedListBox _items = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    readonly List<DeskItem> _desk;
    TabControl? _tabs;
    int _current = -1;
    bool _renaming, _ui;

    // ---- fanen Baggrund ----
    readonly RadioButton _rBranded = new() { Text = L.T("Cefikon-logobaggrund", "Cefikon logo background"), AutoSize = true };
    readonly RadioButton _rImage = new() { Text = L.T("Brug et billede", "Use an image"), AutoSize = true };
    readonly RadioButton _rColor = new() { Text = L.T("Brug en ensfarvet baggrund", "Use a solid colour"), AutoSize = true };
    readonly RadioButton _rKeep = new() { Text = L.T("Behold den aktuelle Windows-baggrund (profilen ændrer den ikke)", "Keep the current Windows wallpaper (this profile does not change it)"), AutoSize = true };
    readonly PictureBox _thumb = new() { Width = 360, Height = 203, BackColor = Color.Black, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
    readonly Label _fileLabel = new() { AutoSize = true, Text = L.T("Intet billede valgt", "No image selected") };
    readonly Button _browse = new() { Text = L.T("Gennemse…", "Browse…"), AutoSize = true };
    readonly Button _useCurrent = new() { Text = L.T("Brug aktuel baggrund", "Use current wallpaper"), AutoSize = true };
    readonly Button _colorBtn = new() { Text = L.T("Vælg farve…", "Choose colour…"), AutoSize = true };
    readonly Panel _swatch = new() { Width = 40, Height = 24, BorderStyle = BorderStyle.FixedSingle };
    readonly ComboBox _fit = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    readonly CheckBox _sameAll = new() { Text = L.T("Samme baggrund på alle skærme", "Same wallpaper on all displays"), AutoSize = true };
    readonly ComboBox _monitor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    readonly CheckBox _label = new() { Text = L.T("Vis profilnavn nederst til højre på skrivebordet (over uret)", "Show profile name at the bottom right of the desktop (above the clock)"), AutoSize = true };
    readonly CheckBox _adopt = new() { Text = L.T("Gem baggrund, jeg selv skifter i Windows, på den aktive profil", "Save a wallpaper I change in Windows to the active profile"), AutoSize = true };
    readonly Button _applyNow = new() { Text = L.T("Anvend baggrund nu", "Apply wallpaper now"), AutoSize = true };
    readonly Label _warn = new() { AutoSize = true, ForeColor = Color.Firebrick, MaximumSize = new Size(480, 0) };
    readonly List<MonitorInfo> _monitors = WallApi.Monitors();

    static readonly (string Label, FitMode Mode)[] Fits =
    {
        (L.T("Fyld", "Fill"), FitMode.Fill), (L.T("Tilpas", "Fit"), FitMode.Fit), (L.T("Stræk", "Stretch"), FitMode.Stretch),
        (L.T("Centrer", "Center"), FitMode.Center), (L.T("Flise", "Tile"), FitMode.Tile), (L.T("Udvid", "Span"), FitMode.Span),
    };

    public EditorForm(Config cfg)
    {
        _cfg = cfg;
        Text = L.T("Desktop Profiler — rediger profiler", "Desktop Profiler — edit profiles");
        Width = 940; Height = 820; StartPosition = FormStartPosition.CenterScreen;

        _desk = Switcher.Enumerate()
            .Where(i => Rules.IsManaged(cfg, i.Key, i.Attrs))
            .OrderBy(i => i.FileName, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (var d in _desk) _items.Items.Add(d);

        var left = new TableLayoutPanel { Dock = DockStyle.Left, Width = 200, RowCount = 2, ColumnCount = 1 };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(_profiles, 0, 0);
        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var add = new Button { Text = L.T("Ny", "New") }; var del = new Button { Text = L.T("Slet", "Delete") };
        add.Click += (_, _) => AddProfile(); del.Click += (_, _) => DeleteProfile();
        btns.Controls.AddRange(new Control[] { add, del });
        left.Controls.Add(btns, 0, 1);

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 190, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(6) };
        top.Controls.Add(new Label { Text = L.T("Navn", "Name"), AutoSize = true }); top.Controls.Add(_name);
        top.Controls.Add(new Label { Text = L.T("Genvejstast til denne profil (valgfri, fx Ctrl+Alt+F1)", "Hotkey for this profile (optional, e.g. Ctrl+Alt+F1)"), AutoSize = true }); top.Controls.Add(_hotkey);
        top.Controls.Add(new Label { Text = L.T("Skift-genvej: skifter til næste profil (fælles for alle)", "Switch hotkey: goes to the next profile (shared)"), AutoSize = true }); top.Controls.Add(_cycle);
        _cycle.Text = cfg.CycleHotkey;
        top.Controls.Add(_showAll);
        _showAll.CheckedChanged += (_, _) => _items.Enabled = !_showAll.Checked;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40 };
        var ok = new Button { Text = L.T("Gem", "Save"), DialogResult = DialogResult.OK };
        var cancel = new Button { Text = L.T("Annuller", "Cancel"), DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) =>
        {
            Commit();
            var noImg = _cfg.Profiles.Where(x => x.Wallpaper.Mode == WallMode.Image && string.IsNullOrEmpty(x.Wallpaper.Image) && x.Wallpaper.MonitorImages.Count == 0).Select(x => x.Name).ToList();
            if (noImg.Count > 0)
                MessageBox.Show(this, L.T("Disse profiler er sat til «Brug et billede», men har intet billede valgt: ", "These profiles are set to \"Use an image\" but have no image selected: ") + string.Join(", ", noImg) + L.T(".\n\nDe får en ensfarvet baggrund med profilnavn, indtil du vælger et billede (Gennemse…).", ".\n\nThey get a solid background until you choose an image (Browse…)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        bottom.Controls.AddRange(new Control[] { cancel, ok });
        AcceptButton = ok; CancelButton = cancel;

        var tabs = _tabs = new TabControl { Dock = DockStyle.Fill };
        var tabDesk = new TabPage(L.T("Skrivebord", "Desktop")); tabDesk.Controls.Add(_items);
        var tabWall = new TabPage(L.T("Baggrund", "Wallpaper")) { AutoScroll = true };
        BuildWallpaperTab(tabWall);
        tabs.TabPages.Add(tabDesk); tabs.TabPages.Add(tabWall);

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(tabs); right.Controls.Add(top);
        Controls.Add(right); Controls.Add(left); Controls.Add(bottom);

        foreach (var p in _cfg.Profiles) _profiles.Items.Add(p.Name);
        _profiles.SelectedIndexChanged += (_, _) => { if (_renaming) return; Commit(); LoadProfile(_profiles.SelectedIndex); };
        if (_profiles.Items.Count > 0) _profiles.SelectedIndex = 0;
    }

    /// <summary>Kun til test: tager billede af formularen (fanen Baggrund) uden at vise den.</summary>
    public void Snap(string path)
    {
        StartPosition = FormStartPosition.Manual; Location = new Point(-5000, -5000);
        Show(); Application.DoEvents();
        if (_tabs != null) _tabs.SelectedIndex = 1;
        Application.DoEvents();
        using var bmp = new Bitmap(Width, Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        Close();
    }

    // ================= fanen Baggrund =================

    void BuildWallpaperTab(TabPage tab)
    {
        var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(10) };
        f.Controls.Add(new Label { Text = L.T("Skrivebordsbaggrund for denne profil", "Desktop wallpaper for this profile"), AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 0, 0, 6) });
        foreach (var r in new[] { _rImage, _rColor, _rBranded, _rKeep }) { r.Margin = new Padding(0, 2, 0, 2); f.Controls.Add(r); r.CheckedChanged += (_, _) => { if (!_ui) { ReadWall(); EnableWall(); } }; }

        _thumb.Margin = new Padding(0, 10, 0, 4); f.Controls.Add(_thumb);
        var fileRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        fileRow.Controls.AddRange(new Control[] { _browse, _useCurrent, _fileLabel });
        _fileLabel.Margin = new Padding(10, 7, 0, 0);
        f.Controls.Add(fileRow);

        var colorRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 8, 0, 0) };
        colorRow.Controls.AddRange(new Control[] { _colorBtn, _swatch });
        _swatch.Margin = new Padding(8, 3, 0, 0);
        f.Controls.Add(colorRow);

        var fitRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 8, 0, 0) };
        fitRow.Controls.Add(new Label { Text = L.T("Billedtilpasning", "Image fit"), AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        foreach (var (label, _) in Fits) _fit.Items.Add(label);
        fitRow.Controls.Add(_fit);
        f.Controls.Add(fitRow);

        var monRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 8, 0, 0) };
        monRow.Controls.Add(_sameAll);
        foreach (var m in _monitors) _monitor.Items.Add(m.Label);
        if (_monitor.Items.Count > 0) _monitor.SelectedIndex = 0;
        monRow.Controls.Add(_monitor);
        _monitor.Margin = new Padding(10, 0, 0, 0);
        f.Controls.Add(monRow);
        if (_monitors.Count < 2) { _sameAll.Enabled = false; _monitor.Visible = false; }

        _label.Checked = _cfg.ShowProfileLabel; _label.Margin = new Padding(0, 14, 0, 0);
        _label.CheckedChanged += (_, _) => _cfg.ShowProfileLabel = _label.Checked;
        f.Controls.Add(_label);
        _adopt.Checked = _cfg.AdoptManualWallpaper; _adopt.Margin = new Padding(0, 6, 0, 0);
        _adopt.CheckedChanged += (_, _) => _cfg.AdoptManualWallpaper = _adopt.Checked;
        f.Controls.Add(_adopt);

        _applyNow.Margin = new Padding(0, 10, 0, 0); f.Controls.Add(_applyNow);
        _warn.Margin = new Padding(0, 6, 0, 0); f.Controls.Add(_warn);
        tab.Controls.Add(f);

        _browse.Click += (_, _) => Browse();
        _useCurrent.Click += (_, _) => UseCurrent();
        _colorBtn.Click += (_, _) => PickColor();
        _fit.SelectedIndexChanged += (_, _) => { if (!_ui) ReadWall(); };
        _sameAll.CheckedChanged += (_, _) => { if (_ui) return; ReadWall(); EnableWall(); RefreshThumb(); };
        _monitor.SelectedIndexChanged += (_, _) => { if (!_ui) RefreshThumb(); };
        _applyNow.Click += (_, _) => ApplyNow();
    }

    WallpaperSettings? W => _current >= 0 && _current < _cfg.Profiles.Count ? _cfg.Profiles[_current].Wallpaper : null;
    string? CurMonitorPath => !_sameAll.Checked && _monitor.SelectedIndex >= 0 && _monitor.SelectedIndex < _monitors.Count ? _monitors[_monitor.SelectedIndex].DevicePath : null;

    void LoadWall(Profile p)
    {
        _ui = true;
        var w = p.Wallpaper;
        _rImage.Checked = w.Mode == WallMode.Image; _rColor.Checked = w.Mode == WallMode.Color;
        _rBranded.Checked = w.Mode == WallMode.Branded; _rKeep.Checked = w.Mode == WallMode.Keep;
        _fit.SelectedIndex = Math.Max(0, Array.FindIndex(Fits, x => x.Mode == w.Fit));
        _sameAll.Checked = w.SameOnAll || _monitors.Count < 2;
        _swatch.BackColor = Color.FromArgb(w.Color >> 16 & 0xFF, w.Color >> 8 & 0xFF, w.Color & 0xFF);
        _ui = false;
        EnableWall(); RefreshThumb(); _warn.Text = "";
    }

    void ReadWall()
    {
        var w = W; if (w == null) return;
        w.Mode = _rImage.Checked ? WallMode.Image : _rColor.Checked ? WallMode.Color : _rKeep.Checked ? WallMode.Keep : WallMode.Branded;
        if (_fit.SelectedIndex >= 0) w.Fit = Fits[_fit.SelectedIndex].Mode;
        w.SameOnAll = _sameAll.Checked || _monitors.Count < 2;
    }

    void EnableWall()
    {
        var img = _rImage.Checked;
        _thumb.Enabled = _browse.Enabled = _useCurrent.Enabled = img;
        _colorBtn.Enabled = _rColor.Checked; _swatch.Enabled = _rColor.Checked;
        _fit.Enabled = img;
        _sameAll.Enabled = img && _monitors.Count > 1;
        _monitor.Enabled = img && !_sameAll.Checked;
        _applyNow.Enabled = !_rKeep.Checked;
    }

    string? SelectedImageName()
    {
        var w = W; if (w == null) return null;
        var mp = CurMonitorPath;
        return mp != null && w.MonitorImages.TryGetValue(mp, out var n) ? n : (mp == null ? w.Image : null);
    }

    void RefreshThumb()
    {
        _thumb.Image?.Dispose(); _thumb.Image = null;
        var name = SelectedImageName();
        _fileLabel.Text = name == null ? L.T("Intet billede valgt", "No image selected") : L.T("Gemt i programmets datamappe", "Stored in the program's data folder");
        if (name == null || _current < 0) return;
        var path = Wallpaper.ResolveImage(_cfg.Profiles[_current], name);
        if (path == null) { _fileLabel.Text = L.T("Billedfilen mangler", "Image file is missing"); return; }
        try { _thumb.Image = Image.FromStream(new MemoryStream(File.ReadAllBytes(path))); _fileLabel.Text = Path.GetFileName(path); }
        catch { _fileLabel.Text = L.T("Billedet kan ikke vises", "The image cannot be displayed"); }
    }

    void SetImage(string sourcePath, FitMode? fit = null)
    {
        var p = _cfg.Profiles[_current]; var w = p.Wallpaper;
        var stored = Wallpaper.StoreImage(p, sourcePath);
        var mp = CurMonitorPath;
        if (mp == null) { w.SameOnAll = true; w.Image = stored; } else { w.SameOnAll = false; w.MonitorImages[mp] = stored; w.Image ??= stored; }
        w.Mode = WallMode.Image;
        if (fit is { } ft) { w.Fit = ft; _ui = true; _fit.SelectedIndex = Math.Max(0, Array.FindIndex(Fits, x => x.Mode == ft)); _ui = false; }
        Wallpaper.Prune(p);
        _ui = true; _rImage.Checked = true; _ui = false;
        EnableWall(); RefreshThumb();
    }

    void Browse()
    {
        if (_current < 0) return;
        using var dlg = new OpenFileDialog { Title = L.T("Vælg baggrundsbillede", "Choose wallpaper image"), Filter = L.T("Billeder", "Images") + "|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff|" + L.T("Alle filer", "All files") + "|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try { SetImage(dlg.FileName); }
        catch (Exception ex) { MessageBox.Show(this, L.T("Billedet kunne ikke kopieres: ", "The image could not be copied: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    void UseCurrent()
    {
        if (_current < 0) return;
        var cur = Wallpaper.CurrentWindowsImage(CurMonitorPath);
        if (cur == null) { MessageBox.Show(this, L.T("Windows bruger ikke et billede som baggrund lige nu (fx ensfarvet eller diasshow).", "Windows is not using an image as wallpaper right now (e.g. solid colour or slideshow)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (Wallpaper.IsOurs(cur.Value.Path)) { MessageBox.Show(this, L.T("Den nuværende baggrund er programmets egen. Vælg et billede med Gennemse, eller skift baggrund i Windows og tryk her igen.", "The current wallpaper is the program's own. Choose an image with Browse, or change the wallpaper in Windows and click here again."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        try { SetImage(cur.Value.Path, cur.Value.Fit); }
        catch (Exception ex) { MessageBox.Show(this, L.T("Baggrunden kunne ikke gemmes: ", "The wallpaper could not be saved: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    void PickColor()
    {
        var w = W; if (w == null) return;
        using var dlg = new ColorDialog { FullOpen = true, Color = _swatch.BackColor };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        w.Color = dlg.Color.R << 16 | dlg.Color.G << 8 | dlg.Color.B;
        _swatch.BackColor = dlg.Color;
    }

    void ApplyNow()
    {
        if (_current < 0) return;
        Commit();
        var warn = Wallpaper.Apply(_cfg, _cfg.Profiles[_current]);
        _warn.Text = warn ?? "";
    }

    // ================= profiler =================

    void LoadProfile(int i)
    {
        _current = i;
        if (i < 0) return;
        var p = _cfg.Profiles[i];
        _name.Text = p.Name; _hotkey.Text = p.Hotkey; _showAll.Checked = p.ShowAll;
        _items.Enabled = !p.ShowAll;
        for (int k = 0; k < _items.Items.Count; k++)
            _items.SetItemChecked(k, p.Visible.Contains(((DeskItem)_items.Items[k]).Key, StringComparer.OrdinalIgnoreCase));
        LoadWall(p);
    }

    void Commit()
    {
        if (_current < 0 || _current >= _cfg.Profiles.Count) return;
        var p = _cfg.Profiles[_current];
        var oldName = p.Name;
        if (!string.IsNullOrWhiteSpace(_name.Text)) p.Name = _name.Text.Trim();
        if (_cfg.ActiveProfile == oldName) _cfg.ActiveProfile = p.Name;
        p.Hotkey = _hotkey.Text.Trim();
        _cfg.CycleHotkey = _cycle.Text.Trim();
        p.ShowAll = _showAll.Checked;
        // behold markeringer for elementer, der ikke ligger på skrivebordet lige nu
        var onDesk = _desk.Select(d => d.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keep = p.Visible.Where(v => !onDesk.Contains(v)).ToList();
        p.Visible = keep.Concat(_items.CheckedItems.Cast<DeskItem>().Select(d => d.Key)).ToList();
        ReadWall();
        if (_profiles.Items.Count > _current && (string)_profiles.Items[_current] != p.Name)
        {
            _renaming = true;
            try { _profiles.Items[_current] = p.Name; _profiles.SelectedIndex = _current; }
            finally { _renaming = false; }
        }
    }

    void AddProfile()
    {
        Commit();
        _cfg.Profiles.Add(new Profile { Name = L.T("Ny profil", "New profile"), Wallpaper = { Mode = WallMode.Keep }, Hotkey = $"Ctrl+Alt+F{Math.Min(12, _cfg.Profiles.Count + 1)}" });
        _profiles.Items.Add(L.T("Ny profil", "New profile"));
        _profiles.SelectedIndex = _profiles.Items.Count - 1;
    }

    void DeleteProfile()
    {
        if (_current < 0 || _cfg.Profiles.Count <= 1) return;
        var i = _current; _current = -1;
        _cfg.Profiles.RemoveAt(i); _profiles.Items.RemoveAt(i);
        _profiles.SelectedIndex = Math.Min(i, _profiles.Items.Count - 1);
    }
}
