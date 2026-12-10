# Security and transparency

Desktop Profiler is a visual filter for your own desktop. It is **not** a security product.

## What the program does
| Area | What happens | Where in the code |
|---|---|---|
| Desktop items | Sets/removes the `Hidden` + `System` file attributes on items in your own desktop folder. Nothing is moved, renamed or deleted. | `src/Switcher.cs` |
| Icon positions | Reads icon names/positions from the desktop list view (cross-process memory read of Explorer) and restores them with `LVM_SETITEMPOSITION`. | `src/DesktopList.cs` |
| Wallpaper | Windows `IDesktopWallpaper` COM API. Picked images are copied into the program's own data folder. | `src/DesktopWallpaperApi.cs`, `src/Wallpaper.cs` |
| Install | Copies itself to `%LOCALAPPDATA%\Programs\Desktop Profiler`, adds an Uninstall entry and a Start-menu shortcut (current user only, no admin). | `src/Installer.cs` |
| Optional helper | Only if you accept it (one UAC prompt): a scheduled task runs a copy of the program from `C:\Program Files\DesktopProfiler` to hide shortcuts on the shared desktop. It validates file names and only changes attributes on files directly in `C:\Users\Public\Desktop`. Removed on uninstall. | `src/PublicHelper.cs` |
| Network | None. No telemetry, no update check, no data collection. | (no networking code) |

## Why antivirus tools may warn
The program reads memory of `explorer.exe` (to get icon positions) and can register a
scheduled task with elevated rights (optional helper). Both are visible in the source above.
Read the code, or build it yourself (see README).

## Verify your download
Release files are built by GitHub Actions from the tagged source. Each release lists a SHA-256
checksum and a build provenance attestation:

```powershell
Get-FileHash .\DesktopProfiler-1.4.0.zip -Algorithm SHA256   # the attestation covers the zip file
gh attestation verify .\DesktopProfiler-1.4.0.zip --repo Cefikon/desktop-profiler
```

## Report a vulnerability
Open a GitHub issue marked "security" (no sensitive details), or contact Cefikon ApS via
cefikon.dk.
