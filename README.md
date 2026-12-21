# Clevo Keyboard Studio

**English** | [Русский](README.ru.md)

Lightweight Windows utility for controlling single-zone RGB keyboard backlighting on **Clevo**-based laptops (via the official `InsydeDCHU.dll` library from Control Center).

Written in pure C# (WinForms, x64) with **zero third-party libraries, drivers, or NuGet packages**. Does not modify BIOS/EC persistent profiles, requires no administrator privileges, and restores the original backlight color on exit by default.

> **Download:** [Download ClevoKeyboardStudio.exe (Releases)](https://github.com/AkiruLs/ClevoKeyboardStudio/releases/latest) — portable, no installer required.

![Clevo Keyboard Studio — compact main window](docs/screenshots/en/01_main.png)

## Features

- **Bilingual UI (English / Russian)** — auto-detects Windows language on first run, with a live **`EN` / `RU`** toggle in the header (no restart required).
- **Contextual layout** — only displays controls relevant to the selected mode; the key-reaction and audio sections collapse cleanly to a single row when turned off.
- **5 lighting modes**:
  - **Static** — smooth live color picker (updates the keyboard in a background thread without UI lag).
  - **Rainbow** — continuous hue cycle across the full spectrum.
  - **Gradient** — customizable palette up to 16 colors (add/remove swatches in one click).
  - **Breathing** — soft pulse using a single color or your full palette.
  - **Screen (Ambilight)** — captures screen color using fast GDI `StretchBlt` into `32×18`. Choose **Dominant** (most frequent color) or **Average** (overall color), and pick the capture area: **Full screen**, **Bottom** (lower third right above the keyboard), or a custom drag-to-select **Region**.
- **Brightness & motion**:
  - **Level** — 5 hardware brightness steps from Control Center.
  - **Max brightness (`10%–100%`)** — always available; smoothly caps output brightness in every mode.
  - **Min brightness (`0%–100%`)** — shown for `Screen` and `Breathing` (and separate **Min brightness** sliders are available inside **Key & click reaction** and **Audio equalizer** so idle backlight can stay off at `0%` or glow softly).
  - **Speed** (`1%–100%`, fine `−0.5` / `+0.5` steps, `Pause / Play`) — shown for animated modes (`Rainbow`, `Gradient`, `Breathing`).
  - **Smoothness** (`0%–100%`) — controls interpolation/smoothing in every non-static mode.
- **Key & click reaction (overlay on any mode)**:
  - Separate toggles for **Keyboard** keys and **Mouse** buttons (`GetAsyncKeyState`, no global hooks).
  - Independent **Attack** (`Instant–450 ms`), **Decay** (`150 ms–2.4 s`), and **Min brightness** (`0%–100%`) sliders.
  - **Stay lit while key is held** — keeps the flash lit until the key/button is released.
  - Flash color options: **Mode color**, **Custom** (cycles through your palette), or **Random** (vivid non-repeating hues).
- **Audio equalizer (WASAPI Loopback FFT)**:
  - Captures system audio directly via Windows WASAPI Loopback across 8 logarithmic bands (`60, 150, 350, 750, 1.5k, 3k, 6k, 12k` Hz).
  - Interactive studio equalizer curve with segmented LED spectrum bars, peak-hold caps, **Sensitivity**, **Min brightness**, and presets (`Flat`, `Bass`, `Vocal`, `Treble`). Double-click or right-click any band to reset it to `1×`.
- **Settings & tray**: minimizes to the system tray when effects are active; saves settings to `%APPDATA%\ClevoKeyboardStudio\settings.ini` (click **Settings folder** in the header to open it directly).

![Active Screen mode, key-press hold reaction, and studio audio equalizer](docs/screenshots/en/02_active_eq.png)

## Live Color Picker

Color preview is dispatched on a background coalescing thread (`BeginSetAllColor`), so dragging across the palette stays smooth.

![Color picker](docs/screenshots/en/03_color_picker.png)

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

## Safety

- Never calls `WriteAppSettings` and does not alter persistent BIOS/EC lighting profiles.
- Applies the same RGB channel scaling as official `CC40` (`R/2, G/2, B/2` for `KbType 6 / 22`).
- **Restore original backlight on exit** is enabled by default.
- Unofficial tool, not affiliated with Clevo — use at your own risk.

## Project Structure

- `Hardware.cs` — `InsydeDCHU.dll` auto-discovery and async sender, GDI screen sampling, `GetAsyncKeyState` input polling, WASAPI Loopback + FFT.
- `StudioControls.cs` — localization helper (`Loc`), custom theme controls (toggles, sliders, segmented bars, LED analyzer EQ curve, fast color picker).
- `Program.cs` — main window, contextual reflow, effects engine, tray icon, and `%APPDATA%` settings persistence.
- `app.ico` — application icon.
- `build.bat` — one-click build script using `csc.exe`.

## License

Licensed under the **MIT License** (see `LICENSE`).
