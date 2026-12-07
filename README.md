# Dark-Light

**English** · [Українська](README.uk.md)

[![CI](https://github.com/Kepar1337/Dark-Light/actions/workflows/ci.yml/badge.svg)](https://github.com/Kepar1337/Dark-Light/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Kepar1337/Dark-Light?label=release)](https://github.com/Kepar1337/Dark-Light/releases/latest)
[![License: GPL v3](https://img.shields.io/badge/license-GPLv3-blue)](LICENSE)

A lightweight Windows system tray app that switches between the light and dark theme **in one click** and changes it **on a schedule**. One process, one `.exe`, no services, no admin rights, no network unless you click "Check for updates".

**[⬇ Download the latest version](https://github.com/Kepar1337/Dark-Light/releases/latest)**

<p align="center">
<img src="docs/widget.png" alt="Desktop widget" width="200">
&nbsp;&nbsp;
<img src="docs/menu.png" alt="Context menu" width="200">
</p>

<p align="center">
<img src="docs/settings.png" alt="Settings window" width="380">
</p>

> The interface is currently in Ukrainian only — see [Known limitations](#known-limitations).

---

## Features

- **Left-click the tray icon** — switch the theme instantly.
- **The icon shows the current theme** — a sun for light, a moon for dark.
- **Schedule** — "light from 08:00, dark from 20:00" (times are configurable). If the PC was off at the switch time, the right theme is applied as soon as the app starts.
- **Manual switching wins over the schedule** — if you change the theme yourself, the schedule stays quiet until its next switch point. This survives a reboot.
- **Floating desktop widget** — a toggle with a caption showing when the next change happens. Drag it anywhere; it remembers its position.
- **Global hotkey** `Ctrl+Alt+D` — works from any app.
- **Start with Windows** — a single checkbox.
- **Updates on request** — tray menu → "Перевірити оновлення" shows what changed and installs the new version in one click.

---

## Installation

1. Download `DarkLight.exe` from the [Releases](https://github.com/Kepar1337/Dark-Light/releases/latest) page.
2. You need the **.NET 10 Desktop Runtime (x64)** — [dotnet.microsoft.com/download/dotnet/10.0](https://dotnet.microsoft.com/download/dotnet/10.0). If it's missing, Windows will tell you on first launch.
3. Put `DarkLight.exe` in any folder (for example, `%LOCALAPPDATA%\Programs\DarkLight`) and run it.
4. To start it with Windows, tick **«Запускати разом із Windows»** (Start with Windows) in the settings.

Each release ships a `DarkLight.exe.sha256` checksum next to the `.exe`, if you want to verify the file:

```powershell
Get-FileHash DarkLight.exe -Algorithm SHA256
```

There's no installer — it's a single file that writes nothing to the system except two registry values under `HKEY_CURRENT_USER`.

> **SmartScreen.** The file isn't code-signed, so on first launch Windows may show "Windows protected your PC". Click **More info → Run anyway**.

### Building from source

```
dotnet test
dotnet publish src/DarkLight/DarkLight.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

The output is `publish/DarkLight.exe`, about 2.8 MB.

---

## Usage

### Tray

| Action | Result |
|---|---|
| Left click | Switch theme |
| Hover | Current theme and the time of the next scheduled change |
| Right click | Menu: theme, schedule, widget, settings, about, exit |

Windows 11 hides icons of new apps in the overflow area (the `^` arrow next to the clock). To pin the icon to the taskbar: **Settings → Personalization → Taskbar → Other system tray icons** → turn on `DarkLight`.

### Widget

- Drag it by any point of the background.
- Click the toggle to switch the theme.
- Double-click the background to open settings.
- Right-click for the same menu as in the tray.
- `Alt+F4` hides it (the app keeps running in the tray).

### Schedule

Tick **«Автоматично міняти тему за розкладом»** (change the theme automatically on a schedule) and set two times in `HH:mm` format. The schedule works correctly across midnight — for example, "light from 22:00, dark from 06:00".

If you switch the theme manually at 21:00, the schedule won't flip it back — it takes control again at 08:00, its next switch point.

### Files

| What | Where |
|---|---|
| Settings | `%APPDATA%\DarkLight\settings.json` |
| Logs | `%APPDATA%\DarkLight\logs\darklight-*.log` (7 days, up to 1 MB per file) |
| Autostart | `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`, value `DarkLight` |
| Windows theme | `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize` |

To remove the app completely: turn off autostart, exit the app, delete the `.exe` and the `%APPDATA%\DarkLight` folder.

---

## Known limitations

- **Older apps don't repaint.** Windows broadcasts a theme-change message, but apps built on older Win32 versions ignore it. Their windows keep the previous theme until the app itself is restarted. This is Windows behavior, not Dark-Light; the app deliberately does **not** restart `explorer.exe`, because that closes open File Explorer windows.
- **The hotkey may be taken.** If `Ctrl+Alt+D` is already registered by another app, the settings will say so — pick a different combination.
- **One instance per session.** With fast user switching or several RDP sessions, each session runs its own instance — the Windows theme is set per user.
- **Accent color and wallpaper are left alone** — on purpose, so your settings don't break.
- **The interface is Ukrainian only.**

---

## Under the hood

- .NET 10, WPF, x64. MVVM + `Microsoft.Extensions.Hosting`.
- The theme is applied by writing `AppsUseLightTheme` and `SystemUsesLightTheme` and broadcasting `WM_SETTINGCHANGE`/`ImmersiveColorSet` with a 100 ms timeout.
- The schedule is checked every 30 seconds, and also after waking from sleep, a system time change and a session unlock.
- At idle: about 26 MB of private memory, 0% CPU.
- No network requests except the manual "Check for updates", and no telemetry.

Project docs (in Ukrainian): [PLAN.md](PLAN.md) — the idea and priorities, [SPEC.md](SPEC.md) — the technical specification (section 15 lists deviations made during implementation).

---

## Contributing

Bug reports and suggestions go to [Issues](https://github.com/Kepar1337/Dark-Light/issues). Please attach `%APPDATA%\DarkLight\logs\darklight-*.log` to bug reports.

Before opening a pull request, make sure `dotnet build` and `dotnet test` pass: `TreatWarningsAsErrors` is on, so any warning fails the build. Code and commit messages are in English; the interface and project docs are in Ukrainian.

---

## License

[GNU General Public License v3.0](LICENSE).

Dark-Light is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU General Public License for more details.
