using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;

namespace DesktopProfiler;

/// <summary>
/// Fælles skrivebord (C:\Users\Public\Desktop) kræver administrator for at ændre attributter.
/// En planlagt opgave med højeste rettigheder kører en beskyttet kopi af exe'en (--helper), som
/// KUN sætter/fjerner Skjult+System på filer direkte i det fælles skrivebord, efter en anmodningsfil.
/// </summary>
public static class PublicHelper
{
    public record Req(string File, bool Hide, int OrigHS);

    const string TaskName = "DesktopProfilerHelper";
    const FileAttributes HS = FileAttributes.Hidden | FileAttributes.System;

    public static string PublicDesktop => Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    static string ReqDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "DesktopProfiler");
    static string ReqFile => Path.Combine(ReqDir, "request.json");
    static string HelperDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "DesktopProfiler");
    static string HelperExe => Path.Combine(HelperDir, "DesktopProfilerHelper.exe");

    /// <summary>Sidste kald til hjælperen fik intet svar (fx fordi en ældre opgave nægter at starte på batteri): menuen tilbyder reparation.</summary>
    public static bool LastRunFailed { get; private set; }

    public static bool IsInstalled() => File.Exists(HelperExe) && Directory.Exists(ReqDir);

    public static bool IsSafeName(string name) =>
        name.Length > 0 && name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    // ---------- kald fra almindelig (ikke-forhøjet) app ----------
    public static bool Run(List<Req> reqs)
    {
        if (!IsInstalled()) return false;
        File.WriteAllText(ReqFile, JsonSerializer.Serialize(reqs));
        var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/run /tn {TaskName}") { CreateNoWindow = true, UseShellExecute = false });
        p?.WaitForExit(5000);
        for (int i = 0; i < 60; i++) // højst 12 s
        {
            Thread.Sleep(200);
            if (!File.Exists(ReqFile)) { LastRunFailed = false; return true; }
        }
        LastRunFailed = true;
        ConfigStore.Log("ADVARSEL: hjælperen behandlede ikke anmodningen i tide. Kører du på batteri, så vælg 'Reparér fælles-hjælper' i menuen (ældre installationer nægter at starte på batteri).");
        return false;
    }

    // ---------- forhøjet hjælper ----------
    public static int HelperMain()
    {
        try
        {
            if (!File.Exists(ReqFile)) return 0;
            var reqs = JsonSerializer.Deserialize<List<Req>>(File.ReadAllText(ReqFile)) ?? new();
            foreach (var r in reqs)
            {
                if (!IsSafeName(r.File)) continue;
                var path = Path.Combine(PublicDesktop, r.File);
                if (!File.Exists(path) && !Directory.Exists(path)) continue;
                var cur = File.GetAttributes(path);
                var want = (cur & ~HS) | (r.Hide ? HS : ((FileAttributes)r.OrigHS & HS));
                if (want != cur) File.SetAttributes(path, want);
            }
            return 0;
        }
        finally { try { File.Delete(ReqFile); } catch { } }
    }

    // ---------- installation (kræver administrator; brugeren godkender UAC) ----------
    static bool IsAdmin() => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    static int Sh(string exe, string args)
    {
        var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit(); return p.ExitCode;
    }

    public static int Install()
    {
        if (!IsAdmin())
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--install-helper") { UseShellExecute = true, Verb = "runas" });
            return 0; // brugeren godkender UAC; den forhøjede kopi gør arbejdet
        }
        Directory.CreateDirectory(HelperDir);
        File.Copy(Environment.ProcessPath!, HelperExe, true);
        Directory.CreateDirectory(ReqDir);
        Sh("icacls.exe", $"\"{ReqDir}\" /grant *S-1-5-32-545:(OI)(CI)M"); // Users: modify (kun anmodningsfilen)
        var tr = $"\\\"{HelperExe}\\\" --helper";
        var rc = Sh("schtasks.exe", $"/create /tn {TaskName} /tr \"{tr}\" /sc once /st 00:00 /rl HIGHEST /f");
        // schtasks' standard er "start ikke på batteri": på en bærbar uden strøm kørte hjælperen derfor aldrig
        if (rc == 0)
        {
            var rs = Sh("powershell.exe", $"-NoProfile -NonInteractive -Command \"Set-ScheduledTask -TaskName {TaskName} -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Minutes 2))\"");
            ConfigStore.Log($"Hjælper: tilladt på batteri (exit {rs}).");
            if (rs != 0) rc = rs;
        }
        ConfigStore.Log($"Hjælper installeret (schtasks exit {rc}).");
        return rc;
    }

    public static int Uninstall()
    {
        if (!IsAdmin())
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--uninstall-helper") { UseShellExecute = true, Verb = "runas" });
            return 0;
        }
        Sh("schtasks.exe", $"/delete /tn {TaskName} /f");
        try { Directory.Delete(HelperDir, true); } catch { }
        try { Directory.Delete(ReqDir, true); } catch { }
        return 0;
    }
}
