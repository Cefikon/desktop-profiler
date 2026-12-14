using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DesktopProfiler;

static class Program
{
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        var li = Array.IndexOf(args, "--lang");
        if (li >= 0 && li + 1 < args.Length) { L.Force(args[li + 1]); args = args.Where((_, k) => k != li && k != li + 1).ToArray(); }
        ApplicationConfiguration.Initialize();
        if (args.Length > 0 && args[0].StartsWith("--"))
        {
            AttachConsole(-1);
            return Cli(args);
        }
        if (!Installer.RunningFromInstallDir())
        {
            // aldrig opret data ved en exe i en synkroniseret mappe: start den installerede kopi, eller tilbyd installation
            if (File.Exists(Installer.InstalledExe))
            {
                // nyere version end den installerede: tilbyd opdatering (profiler og indstillinger bevares)
                if (Installer.IsNewerThanInstalled())
                {
                    var upd = MessageBox.Show(
                        L.T("Der er allerede installeret en ældre version af Desktop Profiler.\n\nOpdatér nu? Dine profiler og indstillinger bevares.", "An older version of Desktop Profiler is already installed.\n\nUpdate now? Your profiles and settings are kept."),
                        "Desktop Profiler", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (upd == DialogResult.Yes) return Installer.Install(null);
                }
                Process.Start(new ProcessStartInfo(Installer.InstalledExe) { UseShellExecute = true });
                return 0;
            }
            var dev = Environment.GetEnvironmentVariable("DP_DEV") == "1";
            if (!dev)
            {
                var ask = MessageBox.Show(
                    L.T("Desktop Profiler er ikke installeret.\n\nInstallér nu (ingen administrator, kan afinstalleres under Apps)?", "Desktop Profiler is not installed.\n\nInstall now (no administrator needed, can be uninstalled under Apps)?"),
                    "Desktop Profiler", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ask != DialogResult.Yes) return 0;
                return Installer.Install(null);
            }
        }
        using var mutex = new Mutex(true, "Cefikon.DesktopProfiler", out var first);
        if (!first) return 0;
        Application.Run(new TrayApp(ConfigStore.Load()));
        return 0;
    }

    static int Cli(string[] args)
    {
        try
        {
            switch (args[0])
            {
                case "--selftest": return SelfTest.Run();
                case "--apply":
                {
                    var cfg = ConfigStore.Load();
                    var p = cfg.Profiles.FirstOrDefault(x => x.Name.Equals(args.ElementAtOrDefault(1), StringComparison.OrdinalIgnoreCase));
                    if (p == null) { Console.WriteLine(L.T("Ukendt profil. Kendte: ", "Unknown profile. Known: ") + string.Join(", ", cfg.Profiles.Select(x => x.Name))); return 2; }
                    Switcher.Apply(cfg, p); Console.WriteLine("OK: " + p.Name); return 0;
                }
                case "--showall":
                {
                    var cfg = ConfigStore.Load(); Switcher.ShowAll(cfg); Console.WriteLine("OK: alt vist"); return 0;
                }
                case "--install":
                {
                    var i = Array.IndexOf(args, "--data");
                    return Installer.Install(i >= 0 && i + 1 < args.Length ? args[i + 1] : null);
                }
                case "--uninstall": return Installer.Uninstall();
                case "--flyout-snap":
                {
                    var app = new TrayApp(ConfigStore.Load(), preview: true);
                    app.SnapFlyout(args[1]); app.Quit(); return 0;
                }
                case "--wallpaper-snap":
                {
                    var c = ConfigStore.Load(); var sc = Screen.PrimaryScreen!;
                    Console.WriteLine(Wallpaper.RenderBranded(c, args[1], sc.Bounds.Width, sc.Bounds.Height)); return 0;
                }
                case "--hotkey-test":   // test: kan genvejen registreres på denne computer?
                {
                    foreach (var combo in args.Skip(1))
                    {
                        bool ok = Rules.TryParseHotkey(combo, out var hm, out var hv);
                        using var hw = new HotkeyWindow();
                        Console.WriteLine($"{combo}: " + (ok && hw.Register(1, hm, hv) ? "OK" : "IKKE registreret"));
                        hw.UnregisterAll();
                    }
                    return 0;
                }
                case "--label-test":   // test: viser profilnavnet i 6 sek.
                {
                    using var l = new ProfileLabel(); l.Update(args[1], onTop: args.Length < 3);
                    var t = new System.Windows.Forms.Timer { Interval = 6000 }; t.Tick += (_, _) => Application.ExitThread(); t.Start();
                    Application.Run(); return 0;
                }
                case "--wallpaper-status":
                {
                    foreach (var kv in WallApi.CurrentPaths()) Console.WriteLine($"skaerm={kv.Key}|fil={kv.Value}");
                    Console.WriteLine($"fit={WallApi.GetFit()}|farve={WallApi.GetColor():X6}"); return 0;
                }
                case "--wallpaper-set":   // test: --wallpaper-set <fil|""> <fit> <rrggbb>
                {
                    WallApi.SetAll(args[1]); WallApi.SetFit(Enum.Parse<FitMode>(args[2])); WallApi.SetColor(Convert.ToInt32(args[3], 16)); return 0;
                }
                case "--editor-snap":
                {
                    using var f = new EditorForm(ConfigStore.Load()); f.Snap(args[1]); return 0;
                }
                case "--helper": return PublicHelper.HelperMain();
                case "--install-helper": return PublicHelper.Install();
                case "--uninstall-helper": return PublicHelper.Uninstall();
                case "--list":
                    foreach (var s in DesktopList.Snapshot()) Console.WriteLine($"{s.Name}|{s.X}|{s.Y}");
                    return 0;
                default: Console.WriteLine("Brug: --selftest | --apply <profil> | --showall | --install | --uninstall | --list"); return 2;
            }
        }
        catch (Exception ex) { ConfigStore.Log("FEJL: " + ex); Console.WriteLine("FEJL: " + ex.Message); return 1; }
    }
}

static class SelfTest
{
    static int _fail;
    static void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) _fail++; }

    public static int Run()
    {
        Check("lnk skjuler endelse", Rules.DisplayName("Gemini.lnk", false, false) == "Gemini");
        Check("url skjuler endelse", Rules.DisplayName("sharepoint.url", false, false) == "sharepoint");
        Check("txt viser endelse når HideFileExt=0", Rules.DisplayName("powershell.txt", false, false) == "powershell.txt");
        Check("txt skjuler endelse når HideFileExt=1", Rules.DisplayName("powershell.txt", false, true) == "powershell");
        Check("mappe uændret", Rules.DisplayName("project", true, true) == "project");

        var møde = new Profile { Name = "Møde", Visible = { "project" } };
        var alt = new Profile { Name = "Alt", ShowAll = true };
        Check("whitelist: nyt element skjult", !Rules.IsVisible(møde, "ny fil.docx"));
        Check("whitelist: markeret element synligt (case-insensitiv)", Rules.IsVisible(møde, "PROJECT"));
        Check("vis alt: nyt element synligt", Rules.IsVisible(alt, "ny fil.docx"));

        var cfg = new Config();
        Check("desktop.ini (Skjult+System) røres ikke",
            !Rules.IsManaged(cfg, "desktop.ini", FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive));
        Check("almindelig fil styres", Rules.IsManaged(cfg, "a.txt", FileAttributes.Archive));
        cfg.OrigAttrs["a.txt"] = (int)FileAttributes.Archive;
        Check("fil vi selv har skjult styres stadig (orig huskes)",
            Rules.IsManaged(cfg, "a.txt", FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive));

        Check("helper afviser sti-trick", !PublicHelper.IsSafeName(@"..\evil.lnk") && !PublicHelper.IsSafeName(@"a\b.lnk") && !PublicHelper.IsSafeName(""));
        Check("helper accepterer normalt navn", PublicHelper.IsSafeName("Adobe Acrobat.lnk"));
        Check("fælles-nøgle adskilles fra eget", new DeskItem("a.lnk", "a", false, 0, true).Key == "public:a.lnk" && new DeskItem("a.lnk", "a", false, 0).Key == "a.lnk");

        Check("hotkey Ctrl+Alt+1", Rules.TryParseHotkey("Ctrl+Alt+1", out var m, out var vk) && m == 3 && vk == '1');
        Check("hotkey Ctrl+Shift+F5", Rules.TryParseHotkey("Ctrl+Shift+F5", out _, out var f) && f == 0x74);
        Check("hotkey uden modifier afvises", !Rules.TryParseHotkey("A", out _, out _));
        Check("hotkey ukendt modifier afvises", !Rules.TryParseHotkey("Foo+1", out _, out _));

        var old = System.Text.Json.JsonSerializer.Deserialize<Config>("{\"Profiles\":[{\"Name\":\"Gammel\",\"Hotkey\":\"Ctrl+Alt+1\",\"ShowAll\":true,\"Visible\":[]}]}")!;
        var mig = Config.CreateDefault(); mig.Profiles[0].Hotkey = "Ctrl+Alt+2"; mig.Profiles[1].Hotkey = "Ctrl+Shift+F5";
        Check("AltGr-genvej Ctrl+Alt+ciffer flyttes til F-tast, andre røres ikke", ConfigStore.MigrateAltGrHotkeys(mig) && mig.Profiles[0].Hotkey == "Ctrl+Alt+F2" && mig.Profiles[1].Hotkey == "Ctrl+Shift+F5" && !ConfigStore.MigrateAltGrHotkeys(mig));
        Check("standardprofiler bruger ikke AltGr-genveje", Config.CreateDefault().Profiles.All(x => !System.Text.RegularExpressions.Regex.IsMatch(x.Hotkey, @"^Ctrl\+Alt\+[0-9]$")));
        Check("ældre profil uden baggrundsfelter → beholder Windows-baggrund", old.Profiles[0].Wallpaper.Mode == WallMode.Keep && old.Profiles[0].Id.Length == 32);
        var brd = Config.CreateDefault(); brd.Profiles[0].Wallpaper.Mode = WallMode.Branded;
        Check("logobaggrund (fjernet) flyttes til «behold Windows-baggrund»", ConfigStore.MigrateBrandedWallpaper(brd) && brd.Profiles[0].Wallpaper.Mode == WallMode.Keep && !ConfigStore.MigrateBrandedWallpaper(brd));
        var wp = new Profile { Name = "X" }; wp.Wallpaper.Mode = WallMode.Image; wp.Wallpaper.Fit = FitMode.Span; wp.Wallpaper.Image = "bg_1.png"; wp.Wallpaper.MonitorImages["m1"] = "bg_2.png"; wp.Wallpaper.Color = 0x112233;
        var rt = System.Text.Json.JsonSerializer.Deserialize<Profile>(System.Text.Json.JsonSerializer.Serialize(wp))!;
        Check("baggrundsindstillinger rundtur", rt.Wallpaper.Mode == WallMode.Image && rt.Wallpaper.Fit == FitMode.Span && rt.Wallpaper.Image == "bg_1.png" && rt.Wallpaper.MonitorImages["m1"] == "bg_2.png" && rt.Wallpaper.Color == 0x112233);
        Check("tilpasning matcher Windows-værdier", (int)FitMode.Center == 0 && (int)FitMode.Tile == 1 && (int)FitMode.Stretch == 2 && (int)FitMode.Fit == 3 && (int)FitMode.Fill == 4 && (int)FitMode.Span == 5);
        Check("farve RGB→COLORREF", WallApi.ToColorRef(0x112233) == 0x332211u && WallApi.FromColorRef(0x332211u) == 0x112233);
        Check("manglende billede giver null, ikke fejl", Wallpaper.ResolveImage(wp, "findes_ikke.png") == null && Wallpaper.ResolveImage(wp, null) == null);
        Check("egne baggrunde genkendes (generet og kopieret)", Wallpaper.IsOurs(@"C:\x\data\wallpapers\Møde_2560x1440.png") && Wallpaper.IsOurs(@"C:\x\data\backgrounds\0123456789abcdef0123456789abcdef\bg_1.png") && !Wallpaper.IsOurs(@"C:\Users\a\Pictures\foto.jpg"));
        using (var lb = new Bitmap(100, 40)) { using var g3 = Graphics.FromImage(lb); g3.Clear(Color.FromArgb(10, 200, 30)); g3.FillRectangle(Brushes.Red, 20, 10, 20, 10);
            Check("kantfarve aflæses fra hjørner", Wallpaper.EdgeColor(lb)?.ToArgb() == Color.FromArgb(10, 200, 30).ToArgb()); }
        using (var mb = new Bitmap(10, 10)) { using var g4 = Graphics.FromImage(mb); g4.Clear(Color.White); g4.FillRectangle(Brushes.Black, 0, 0, 5, 5);
            Check("forskellige hjørner → ingen kantfarve", Wallpaper.EdgeColor(mb) == null); }
        var json = System.Text.Json.JsonSerializer.Serialize(Config.CreateDefault());
        Check("config rundtur (neutrale standardprofiler, rører ikke baggrund)", System.Text.Json.JsonSerializer.Deserialize<Config>(json)!.Profiles.Count == 2 && Config.CreateDefault().Profiles.All(p => p.Wallpaper.Mode == WallMode.Keep));

        Console.WriteLine(_fail == 0 ? "ALLE BESTÅET" : $"{_fail} FEJLEDE");
        return _fail == 0 ? 0 : 1;
    }
}
