# kjan-gamma

A Windows tray app for adjusting gamma, brightness and contrast separately for each connected screen.

![kjan-gamma window with sliders for three screens](docs/screenshot.png)

## Features

- Gamma, brightness and contrast sliders for every connected screen, labelled with the monitor name
- Exact values can also be typed into the box next to each slider
- Changes apply immediately and are saved per monitor
- Settings are re-applied after sleep, unlock, display configuration changes, or when another program resets them
- **Identify screens** shows each screen's number on that screen
- **Start with Windows** option
- Pause/resume from the tray menu
- Original values are restored on reset and on exit
- Screens left at default values are not modified
- Works with any GPU (AMD, Intel, NVIDIA), including integrated graphics

## Requirements

Windows 10 or 11 (.NET Framework 4.8, included with Windows).

## Installation

1. Download `kjan-gamma.exe` from the [latest release](https://github.com/kjan-si/kjan-gamma/releases/latest).
2. Place it in a permanent location, for example `%LOCALAPPDATA%\Programs\kjan-gamma\`.
3. Run it. The executable is not code-signed, so Windows SmartScreen may show a warning on first run;
   select **More info → Run anyway**.

winget (coming soon):

```
winget install kjan-gamma
```

## Usage

| Action | Result |
| --- | --- |
| Left-click tray icon | Open or hide the window |
| Right-click tray icon | Enable/pause, reset all screens, exit |
| Close the window | App keeps running in the tray |

| Setting | Range | Default |
| --- | --- | --- |
| Gamma | 0.30 – 3.00 | 1.00 |
| Brightness | −50 – +50 | 0 |
| Contrast | 50% – 150% | 100% |

To enter an exact value, click the value box next to a slider, type the value (for example `1.25`,
`+10` or `110%`) and press **Enter**. **Esc** cancels. Values outside the range are set to the
nearest end of the range.

Windows only accepts adjustments within a certain distance from the default. Sliders and typed
values stop at that limit, which depends on the combination of all three settings.

See [CHANGELOG.md](CHANGELOG.md) for changes between versions.

Settings are stored in `%APPDATA%\kjan-gamma\settings.ini`.

## Limitations

- **HDR:** screens in HDR mode ignore gamma ramps.
- **Other color tools:** Night Light, f.lux and GPU control panels write to the same gamma ramp and will
  conflict with kjan-gamma while both are active.

## Uninstallation

1. Untick **Start with Windows** and exit from the tray menu.
2. Delete `kjan-gamma.exe` and the `%APPDATA%\kjan-gamma` folder.

## Building from source

Requires the .NET SDK 8 or newer.

```
dotnet build src/KjanGamma/KjanGamma.csproj -c Release
```

Output: `src/KjanGamma/bin/Release/net48/kjan-gamma.exe`

Pushing a tag matching `vX.Y.Z` (for example `v0.1.0`) triggers a GitHub Actions build that publishes a
release with the executable attached.

`tools/make-icon.ps1` regenerates `assets/kjan-gamma.ico`.

## License

[MIT with the Commons Clause](LICENSE): free to use, modify and share; selling the software or a
product or service based substantially on it is not permitted.
