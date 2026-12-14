using System.Diagnostics;
using Microsoft.Win32;

namespace DesktopProfiler;

/// <summary>Brugerniveau-installation (ingen administrator): kopierer exe, laver Start-menu-genvej og
/// Apps-post (Indstillinger → Apps → Installerede apps), så programmet kan afinstalleres.</summary>
public static class Installer
{
    const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CefikonDesktopProfiler";
    const string Version = "1.5.1";

    public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Desktop Profiler");
    static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Desktop Profiler.lnk");

    public static string InstalledExe => Path.Combine(InstallDir, "DesktopProfiler.exe");
    public static bool RunningFromInstallDir() =>
        string.Equals(Environment.ProcessPath, InstalledExe, StringComparison.OrdinalIgnoreCase);

    static void KillOthers()
    {
        foreach (var p in Process.GetProcessesByName("DesktopProfiler").Where(p => p.Id != Environment.ProcessId))
        { try { p.Kill(); p.WaitForExit(3000); } catch { } }
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>True, hvis den kørende exe har højere version end den installerede.</summary>
    public static bool IsNewerThanInstalled()
    {
        try
        {
            var cur = System.Version.Parse(System.Diagnostics.FileVersionInfo.GetVersionInfo(Environment.ProcessPath!).FileVersion ?? "0.0");
            var ins = System.Version.Parse(System.Diagnostics.FileVersionInfo.GetVersionInfo(InstalledExe).FileVersion ?? "0.0");
            return cur > ins;
        }
        catch { return false; }
    }

    public static int Install(string? dataFrom)
    {
        var src = Environment.ProcessPath!;
        var exe = Path.Combine(InstallDir, "DesktopProfiler.exe");
        KillOthers();
        Directory.CreateDirectory(InstallDir);
        if (!string.Equals(src, exe, StringComparison.OrdinalIgnoreCase)) File.Copy(src, exe, true);

        // eksisterende profiler, ikonplaceringer og oprindelige attributter flyttes med
        var dstData = Path.Combine(InstallDir, "data");
        var srcData = dataFrom ?? Path.Combine(Path.GetDirectoryName(src)!, "data");
        if (!File.Exists(Path.Combine(dstData, "config.json")) && Directory.Exists(srcData)) CopyDir(srcData, dstData);

        using (var k = Registry.CurrentUser.CreateSubKey(UninstKey))
        {
            k.SetValue("DisplayName", "Desktop Profiler");
            k.SetValue("Publisher", "Cefikon ApS");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("InstallLocation", InstallDir);
            k.SetValue("DisplayIcon", exe);
            k.SetValue("UninstallString", $"\"{exe}\" --uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        var lnk = sh.CreateShortcut(ShortcutPath);
        lnk.TargetPath = exe; lnk.WorkingDirectory = InstallDir; lnk.Description = "Desktop Profiler"; lnk.Save();

        // opstart ved login: behold, hvis den var slået til; ellers spørg (forslag: Ja, ellers forsvinder programmet ved genstart)
        bool autostart = TrayApp_AutostartWasOn() ||
            MessageBox.Show(L.T("Skal Desktop Profiler starte automatisk, når du logger på Windows?\n\nEllers skal du selv starte programmet efter en genstart. Du kan ændre det senere i menuen ved det gyldne C.", "Should Desktop Profiler start automatically when you sign in to Windows?\n\nOtherwise you have to start the program yourself after a restart. You can change this later in the menu at the golden C."),
                "Desktop Profiler", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) == DialogResult.Yes;
        if (autostart) { using var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)!; rk.SetValue("DesktopProfiler", $"\"{exe}\""); }

        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        // fælles skrivebord kræver en administrator-hjælper; tilbyd den, hvis den mangler
        if (!PublicHelper.IsInstalled() &&
            MessageBox.Show(L.T("Skal programmet også kunne skjule genvejene på det fælles skrivebord?\n\nDet kræver en lille hjælper med administratorrettigheder (ét UAC-klik).", "Should the program also be able to hide shortcuts on the shared desktop?\n\nThis needs a small helper with administrator rights (one UAC click)."),
                "Desktop Profiler", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            PublicHelper.Install();
        MessageBox.Show($"{L.T("Desktop Profiler er installeret i", "Desktop Profiler is installed in")}\n{InstallDir}\n\n{L.T("Den ligger nu i Start-menuen og under Indstillinger → Apps → Installerede apps.", "It is now in the Start menu and under Settings → Apps → Installed apps.")}",
            "Desktop Profiler", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }

    static bool TrayApp_AutostartWasOn() => TrayApp.AutostartOn();

    public static int Uninstall()
    {
        if (MessageBox.Show(L.T("Afinstaller Desktop Profiler?\n\nAlle skjulte skrivebordselementer vises igen, og din oprindelige baggrund gendannes, hvis programmet har ændret den.", "Uninstall Desktop Profiler?\n\nAll hidden desktop items will be shown again and your original wallpaper restored if the program changed it."),
                "Desktop Profiler", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;

        // altid afinstallér den installerede kopi (dens data), aldrig en vilkårlig mappe
        var installed = Path.Combine(InstallDir, "DesktopProfiler.exe");
        if (!string.Equals(Environment.ProcessPath, installed, StringComparison.OrdinalIgnoreCase) && File.Exists(installed))
        {
            Process.Start(new ProcessStartInfo(installed, "--uninstall") { UseShellExecute = true });
            return 0;
        }
        var report = new List<string>();
        KillOthers();
        try
        {
            var cfg = ConfigStore.Load();
            Switcher.ShowAll(cfg);                 // først: alle elementer synlige (bruger hjælperen til fælles skrivebord)
            var restored = Wallpaper.RestoreOriginal(cfg, windowsFallback: false);
            report.Add(L.T("Alle skrivebordselementer vist. ", "All desktop items shown. ") + (restored ? L.T("Baggrund gendannet.", "Wallpaper restored.") : L.T("Baggrunden er ikke ændret af programmet og blev ikke rørt.", "The wallpaper was never changed by the program and was left untouched.")));
        }
        catch (Exception ex) { ConfigStore.Log("FEJL ved afinstallation: " + ex); report.Add("ADVARSEL: kunne ikke vise alle elementer (" + ex.Message + "). Kør «Vis alt» manuelt."); }

        if (PublicHelper.IsInstalled()) { PublicHelper.Uninstall(); report.Add(L.T("Fælles-hjælper fjernes (godkend UAC).", "Shared-desktop helper is being removed (approve UAC).")); }
        using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) rk?.DeleteValue("DesktopProfiler", false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstKey, false);
        try { File.Delete(ShortcutPath); } catch { }

        // mappen er i brug af denne proces: slet den, når processen er afsluttet
        var dir = InstallDir;
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c for /l %i in (1,1,8) do (rmdir /s /q \"{dir}\" 2>nul & if not exist \"{dir}\" exit & ping -n 3 127.0.0.1 >nul)") { CreateNoWindow = true, UseShellExecute = false });
        MessageBox.Show(L.T("Desktop Profiler er afinstalleret.\n\n", "Desktop Profiler has been uninstalled.\n\n") + string.Join("\n", report), "Desktop Profiler", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }
}
