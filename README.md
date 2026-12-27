<div align="center">
  <p>
    <img src="docs/icon.png" alt="Clevo Keyboard Studio" width="144" />
  </p>
  <h1>Clevo Keyboard Studio</h1>
  <p>
    <strong>English</strong> |
    <a href="README.ru.md">Русский</a>
  </p>
  <p>
    <a href="https://github.com/AkiruLs/ClevoKeyboardStudio/releases/latest"><img src="https://img.shields.io/github/v/release/AkiruLs/ClevoKeyboardStudio" alt="Latest Release" /></a>
    <a href="https://github.com/AkiruLs/ClevoKeyboardStudio/releases"><img src="https://img.shields.io/github/downloads/AkiruLs/ClevoKeyboardStudio/total" alt="Downloads" /></a>
    <a href="https://github.com/AkiruLs/ClevoKeyboardStudio/blob/main/LICENSE"><img src="https://img.shields.io/github/license/AkiruLs/ClevoKeyboardStudio" alt="License" /></a>
    <a href="https://github.com/AkiruLs/ClevoKeyboardStudio"><img src="https://img.shields.io/github/languages/code-size/AkiruLs/ClevoKeyboardStudio" alt="Code Size" /></a>
    <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D6" alt="Windows 10/11 x64" />
  </p>
</div>

---

Lightweight Windows studio utility for controlling single-zone RGB keyboard backlighting on **Clevo**-based laptops (via the official `InsydeDCHU.dll` library from Control Center).

Written in pure C# (WinForms, x64) with **zero third-party libraries, drivers, or NuGet packages**. Does not modify BIOS/EC persistent profiles, requires no administrator privileges, runs as a single portable `.exe` (~205 KB), and restores the original backlight color on exit by default.

<p align="center">
  <a href="https://github.com/AkiruLs/ClevoKeyboardStudio/releases/latest">
    <img src="docs/badge_download_en.svg" alt="Get it on GitHub" height="64" />
  </a>
</p>

![Clevo Keyboard Studio — main Lighting view](docs/screenshots/en/01_main.png)

## Features

- **Modern Dark Studio UI & Live Preview** — frameless Windows 11 rounded dark interface with a real-time glowing keyboard preview (`raw` vs `calibrated` color toggle) and 4 clean workspaces: **Lighting**, **Reaction & Audio**, **Calibration**, and **Presets**.
- **Bilingual UI (English / Russian)** — auto-detects Windows language on first run, with a live **`EN` / `RU`** switch in the top bar (no restart required).
- **Built-in GitHub Auto-Updater** — checks GitHub Releases on startup (can be disabled in settings) or manually via **Check for updates**. When a newer version is released, an **Update** banner appears in the sidebar showing release notes; downloading and replacing the `.exe` happens **only when you click Download & update**, verified against official GitHub domains and PE header checks.
- **5 Lighting Modes**:
  - **Static** — quick color swatches plus a frameless live HSV/RGB/HEX color picker with a **Screen Eyedropper (`Picker`)**.
  - **Rainbow** — continuous hue cycle across the full spectrum.
  - **Gradient** — customizable palette up to 16 colors (add/remove/edit swatches in one click).
  - **Breathing** — soft pulse using a single color or your full palette.
  - **Screen (Ambilight)** — zero-allocation persistent DIB section screen capture (`32×18`) with minimal CPU overhead. Choose **Dominant** (most frequent color) or **Average** (overall color), and pick the capture area: **Full screen**, **Bottom** (lower third right above the keyboard), or a custom drag-to-select **Region**.
- **Brightness & Motion**:
  - **Level** — 5 hardware brightness steps from Control Center.
  - **Max brightness (`10%–100%`)** — always available; smoothly caps output brightness in every mode.
  - **Min brightness (`0%–100%`)** — shown for `Screen` and `Breathing` (plus independent **Min brightness** sliders inside **Key & click reaction** and **Audio equalizer** so idle backlight can stay off at `0%` or glow softly).
  - **Speed** (`1%–100%`, fine `−0.5` / `+0.5` steps, `Pause / Play`) — shown for animated modes (`Rainbow`, `Gradient`, `Breathing`).
  - **Smoothness** (`0%–100%`) — controls interpolation/smoothing in every non-static mode.
- **Key & Click Reaction (overlay on any mode)**:
  - Separate toggles for **Keyboard** keys and **Mouse** clicks (works with any mouse via `GetAsyncKeyState`, no global hooks).
  - Independent **Attack** (`Instant–450 ms`), **Decay** (`150 ms–2.4 s`), **Min brightness** (`0%–100%`), and **Stay lit while key is held**.
  - Flash color modes: **Mode**, **Custom** (cycles through your palette), **Random** (vivid non-repeating hues), or **Per-key** (assign a custom backlight color to individual keys).
- **Audio Equalizer (WASAPI Loopback FFT)**:
  - Captures system audio directly via Windows WASAPI Loopback across 8 logarithmic bands (`60, 150, 350, 750, 1.5k, 3k, 6k, 12k` Hz).
  - Zero-allocation studio equalizer curve with segmented LED bars, peak-hold caps, **Sensitivity**, **Min brightness**, and presets (`Flat`, `Bass`, `Vocal`, `Treble`). Double-click or right-click any band to reset it to `1×`.
- **Keyboard RGB Calibration & White Test** — tune individual `R / G / B` channel multipliers (`50%–100%`) to compensate for LED tint, with side-by-side raw/calibrated swatches and a toggleable **Test pure white** mode.
- **Presets & `.clevopreset` Files** — 4 quick preset slots (saving mode, colors, palette, EQ, and per-key map) plus **Export / Import `.clevopreset`** files to back up or share setups.
- **Auto-save, Tray, Single-Instance & Sleep Recovery**:
  - Switch between **Auto-save** and manual **Save** (with an unsaved-changes confirmation prompt on exit).
  - Re-launching the `.exe` brings the existing or tray window to the foreground instead of opening a duplicate.
  - Automatically restores your active lighting after Windows sleep / lid open when the laptop EC resets the keyboard to its default color.
  - Stores settings cleanly in `%APPDATA%\ClevoKeyboardStudio\settings.ini` (open directly via **Calibration → Settings folder**).

![Key & click reaction and 8-band WASAPI audio equalizer](docs/screenshots/en/02_active_eq.png)

## Per-Key Color Mapping

In **Per-key** flash mode, click **Edit** to open the visual keyboard editor. Click any key on screen — or press the physical key on your laptop — to pick the color the keyboard flashes when that key is pressed. Includes a one-click **WASD preset** and fallback behavior for unmapped keys (`Mode color`, `Ignore`, or `Random`).

![Visual per-key color mapping editor](docs/screenshots/en/04_key_editor.png)

## Live Color Picker & Presets

Color preview is dispatched on a background coalescing thread (`BeginSetAllColor`), so dragging across the HSV square or using the **Screen Eyedropper (`Picker`)** stays smooth.

![Live color picker with screen eyedropper](docs/screenshots/en/03_color_picker.png)

![Presets workspace with .clevopreset export and import](docs/screenshots/en/05_presets.png)

## Requirements

- Windows 10 / 11 (x64)
- Official **Control Center** package installed (provides `InsydeDCHU.dll` and the signed `AcpiBridge.sys` driver; the Control Center UI itself does **not** need to stay running).
  - The app **automatically searches** for `InsydeDCHU.dll` next to the `.exe`, in `Program Files (x86)\ControlCenter`, `Program Files\ControlCenter`, `ControlCenter3.0` / `OEM` / `Clevo` folders, and Windows system directories.
  - **Official download sources** (look for the full package containing `InsydeDCHU.dll` and `AcpiBridge.sys`):
    - **CLEVO (official portal):** [clevo.com.tw/e-service/download/default.asp](https://www.clevo.com.tw/e-service/download/default.asp) — select your chassis series (e.g. `NP5_6_7xRNx1`) and `All` / `Others`.
    - **ARDOR GAMING (drivers & software):** [ardor-gaming.com/drivers](https://ardor-gaming.com/drivers/)
    - **Dream Machines (compatible Clevo chassis):** [dreammachines.eu/en/drivers](https://dreammachines.eu/en/drivers) or [dreammachines.pl/en/drivers](https://dreammachines.pl/en/drivers)
    - **Microsoft Store (`Control Center 3.0` by `CLEVO CO.`):** [search in Microsoft Store](https://apps.microsoft.com/search?query=Control+Center+3.0) *(some models still require the vendor driver package for `AcpiBridge.sys` and `InsydeDCHU.dll`)*.
- Tested on **ARDOR GAMING NP5x_60_7x_RNx1** (Clevo `KbType = 6`, Control Center v6.069).

## Building from Source

No Visual Studio or external dependencies required — uses the built-in .NET Framework 4.x compiler:

```bat
build.bat
```

This produces `ClevoKeyboardStudio.exe` in the project directory.

## Safety & Checksum

- Never calls `WriteAppSettings` and does not alter persistent BIOS/EC lighting profiles.
- Applies the same RGB channel scaling as official `CC40` (`R/2, G/2, B/2` for `KbType 6 / 22`).
- **Restore original backlight on exit** is enabled by default.
- Built-in updater only downloads from `github.com/AkiruLs/ClevoKeyboardStudio` / GitHub asset CDN, validates the Windows PE header, and never downloads without your explicit confirmation.
- Unofficial tool, not affiliated with Clevo — use at your own risk.

SHA-256 (`v2.0.0` `ClevoKeyboardStudio.exe`):
`21D47E2718628C01DE5A9DAE2053D656A5CC0750D419E2D195E76641FD75953C`

## Project Structure

- `Hardware.cs` — `InsydeDCHU.dll` auto-discovery & async sender, RGB calibration, zero-alloc DIB screen sampler, `GetAsyncKeyState` per-key polling, WASAPI Loopback + FFT, and GitHub Releases auto-updater.
- `StudioControls.cs` — localization helper (`Loc`), dark studio theme controls (live keyboard preview, toggles, sliders, segmented bars, LED analyzer EQ curve, live color picker + eyedropper, visual per-key editor, update dialog).
- `Program.cs` — frameless 4-tab studio window, effects engine, presets & `.clevopreset` I/O, single-instance wakeup, wake-from-sleep restore, tray icon, and `%APPDATA%` settings persistence.
- `app.ico` — application icon.
- `build.bat` — one-click build script using `csc.exe`.

## License

Licensed under the **MIT License** (see [LICENSE](LICENSE)).
