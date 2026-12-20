# Changelog

All notable changes to kjan-gamma are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.1.0] - 2026-12-20

### Added

- **Manual value entry.** The value shown to the right of each slider (Gamma, Brightness, Contrast)
  is now an editable box, so an exact value can be typed instead of dragging the slider.
  - Type a value and press **Enter**, or move focus elsewhere (Tab or a click), to apply it.
    Press **Esc** to discard the typed text and show the current value again.
  - Accepted formats:

    | Setting | Examples | Notes |
    | --- | --- | --- |
    | Gamma | `1.25`, `1,25`, `0.8` | Rounded to two decimals |
    | Brightness | `10`, `+10`, `-5` | Whole numbers; decimals are rounded |
    | Contrast | `110`, `110%` | The `%` sign is optional |

    Both `.` and `,` work as the decimal separator, whatever the Windows region setting.
  - Values outside a setting's range are set to the nearest end of the range (for example, gamma
    `5` becomes `3.00`), and the screen's status line shows the allowed range.
  - Text that is not a number is rejected: the box goes back to the current value and the status
    line shows the allowed range.
  - Typed values follow the same rules as the slider: they are applied immediately, saved per
    monitor, and, if Windows refuses the value, stop at the furthest value it accepts
    ("Limit reached").

### Changed

- Each slider's value readout is now a text box instead of a plain label. Moving the slider updates
  it as before.

## [1.0.0] - 2026-12-19

### Added

- First release: a Windows tray app with gamma, brightness and contrast sliders for each connected
  screen, labelled with the monitor name.
- Changes apply immediately and are saved per monitor in `%APPDATA%\kjan-gamma\settings.ini`.
- Settings are re-applied after sleep, unlock, display configuration changes, or when another
  program resets them.
- **Identify screens**, **Start with Windows**, pause/resume from the tray menu, and **Reset** /
  **Reset all**.
- Original ramps are restored on reset and on exit; screens left at default values are not modified.

[Unreleased]: https://github.com/kjan-si/kjan-gamma/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/kjan-si/kjan-gamma/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/kjan-si/kjan-gamma/releases/tag/v1.0.0
