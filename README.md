# Desktop Profiler

**Switch your Windows desktop between profiles with one click or a hotkey.**
Each profile shows only the icons you choose, can set its own wallpaper, and shows the profile
name small in the bottom-right corner (above the clock).

*Dansk: se [nederst](#dansk).*

- Nothing is moved, renamed or deleted. Icons are only hidden (`Hidden` + `System` attributes) and return to the same place.
- Free and open source (MIT). No network access, no telemetry.
- English and Danish UI (follows your Windows display language).
- A visual filter for focus and tidy screen sharing. **Not** a security tool.

## Install
1. Download `DesktopProfiler-x.y.z.zip` from [Releases](../../releases) and unzip it.
2. Double-click `DesktopProfiler.exe` and answer **Yes** to "Install now?" (no administrator needed).
3. Click the gold **C** in the system tray. Default profiles: *Work* and *Meeting*. One hotkey (default Ctrl+Alt+Shift+P) switches to the next profile.
4. Right-click the tray icon → *Edit profiles…* to choose icons, wallpaper and hotkeys.

Requires Windows 10/11 x64 and the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
Uninstall: Settings → Apps → Installed apps → Desktop Profiler (hidden items are shown again; if a profile changed your wallpaper, your original wallpaper image is restored, otherwise it is left alone).

### Is it safe?
Read [SECURITY.md](SECURITY.md): exactly what the program touches and where in the code. Verify the download
with the SHA-256 checksum and the build attestation (`gh attestation verify`). The release is built by
GitHub Actions from the tagged source; you can also build it yourself:

```powershell
dotnet build src/DesktopProfiler.csproj -c Release
src\bin\Release\net10.0-windows\DesktopProfiler.exe --selftest --lang en
```

If the exe is unsigned, Windows SmartScreen may show "Windows protected your PC": choose *More info → Run anyway*
after checking the checksum.

## Command line
`--selftest`, `--apply <profile>`, `--showall`, `--list`, `--install`, `--uninstall`, `--lang da|en`.

## Licence
MIT for the code (see [LICENSE](LICENSE)). The Cefikon name and logo are not covered, see [TRADEMARK.md](TRADEMARK.md).

---

## Dansk
Skift dit Windows-skrivebord mellem profiler med ét klik eller en genvejstast. Hver profil viser kun de
ikoner, du vælger, kan sætte sin egen baggrund og viser profilnavnet lille nederst til højre over uret.
Intet flyttes, omdøbes eller slettes: ikoner skjules kun og står samme sted, når du skifter tilbage.
Gratis, open source (MIT), ingen netværksadgang. Installation: hent zip fra *Releases*, pak ud, dobbeltklik
på `DesktopProfiler.exe` og svar Ja. Kræver Windows 10/11 x64 og .NET 10 Desktop Runtime.
Se [SECURITY.md](SECURITY.md) for præcis, hvad programmet rører, og hvordan du kontrollerer downloaden.
