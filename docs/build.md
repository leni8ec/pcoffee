# Building

## Requirements

- Windows 10/11 with the built-in .NET Framework 4.8.
- Compiler shipped with .NET Framework: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
- No NuGet packages, SDK, or Visual Studio.

## Command

The build script compiles every `src\*.cs` file and embeds every `src\lang\*.json` and `src\Icons\*.png` as resources, so adding a language file is enough to extend localization:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
```

Equivalent manual command from the repository root:

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe /out:bin\pcoffee.exe /win32manifest:src\app.manifest /r:System.Drawing.dll /r:System.Windows.Forms.dll /resource:src\lang\en.json,lang.en.json /resource:src\lang\ru.json,lang.ru.json /resource:src\Icons\cup.png,icon.cup.png /resource:src\Icons\cup.steam.png,icon.cup.steam.png src\*.cs
```

Output: `bin\pcoffee.exe` plus `bin\pc.cmd` (local alias shim). The `app.manifest` enables PerMonitorV2 DPI awareness so tray menus render text crisply on scaled displays. Close the running tray (`pc exit`) before rebuilding, because Windows locks an executable that is in use.

Only one binary is shipped. The `pc` alias is created at install time: `pc.cmd` passes `--cli` so `pc` with no arguments prints help, while double-clicking `pcoffee.exe` starts the tray. Scoop exposes both names via `"bin": [["pcoffee.exe", "pc.exe"], "pcoffee.exe"]` in `scoop/pcoffee.json`; `pc.exe` runs `pcoffee.exe` directly, so use `pc help` or `pc st` for CLI use there.

## Local install

Run `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1` to add `bin` to the user PATH and start the tray. Manual equivalent:

```powershell
$dir = (Resolve-Path ".\bin").Path
$cur = [Environment]::GetEnvironmentVariable("Path", "User")
if (($cur -split ";") -notcontains $dir) {
  [Environment]::SetEnvironmentVariable("Path", ($cur.TrimEnd(";") + ";" + $dir), "User")
}
pc install
```

For autostart at logon, put a shortcut to `pc.exe --tray` in `shell:startup` or create a logon task in Task Scheduler. The `--tray` argument starts the icon only, with no console window.
