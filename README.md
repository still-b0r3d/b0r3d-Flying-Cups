# b0r3d Flying Cups

A standalone, zero-dependency native Windows screensaver (`b0r3dFlyingCups.scr`) bringing the classic **b0r3d 95** Flying Cups & Starfield straight to your desktop.

![Green b0r3d mugs flying out of a field of streaking stars, turning as they come closer](docs/images/1-flying-cups.gif)

Version 1.1, for Windows 10 and 11 (high-DPI & multi-monitor ready). Made by [b0r3d.org](https://b0r3d.org).

## Getting it & Installing

1. Download **`b0r3dFlyingCups.scr`** from the Releases page (or build it yourself below). It's a single self-contained file with all art embedded — no installer or runtime needed.
2. Right-click **`b0r3dFlyingCups.scr`** in File Explorer:
   - Click **Test** to launch it fullscreen right away (move the mouse or press any key to exit).
   - Click **Configure** to open the Settings dialog with a live preview.
   - Click **Install** to select it in Windows **Screen Saver Settings** (you can also copy `b0r3dFlyingCups.scr` into `C:\Windows\System32` so it stays permanently listed in the Screen Saver dropdown).
3. Windows SmartScreen may show **"Windows protected your PC"** because this open-source binary isn't code-signed: click **More info**, then **Run anyway**. You can check `b0r3dFlyingCups.scr.sha256` or build it locally from source.

**Updating?** Put the new `b0r3dFlyingCups.scr` where the old one is. Your settings stay.

## What's new in 1.1

- **A clock**, **scan lines**, **cups in mixed colors** and **one big sky across all your monitors** (a beta). All four are off until you turn them on.
- **About ten times faster.** Three screens, one of them 4K, took about 55 ms a frame and now take about 5, so big screens run smoothly too.
- **Big screens are as full as small ones.** On anything bigger than Full HD most cups flew past outside the picture, and a 4K screen was often empty.
- The settings window fits on small screens.

## Features & Settings

Open **Configure** (or click **Settings…** in Windows Screen Saver Settings) to tune the simulation with a live mini-preview:

![The settings window: a live preview with colored cups and the clock, sliders for the cups, speed, stars and size, and the options below](docs/images/5-settings.png)

- **Flying Cups** (`1–20`, default `7`) — number of b0r3d coffee mugs flying through space.
- **Speed** (`25%–250%`, default `100%`) — warp speed of both stars and mugs, delta-time normalized so 60 Hz, 144 Hz, and 240 Hz monitors run identically.
- **Star Density** (`0%–200%`, default `100%`) — density of the 3D streaking starfield.
- **Cup Size** (`50%–180%`, default `100%`) — perspective scale of the mugs.
- **Spin cups** (default `on`) — gently rotates each mug as it flies past.
- **Monitors** (`All monitors` or `Primary monitor only`, default `All monitors`) — spans every connected monitor in native physical pixels (`PerMonitorV2` DPI aware).
- **Rare Ruckus cameo** (default `off`) — enables an occasional deep-space cameo by Ruckus (~once every 45 seconds).
- **Clock** (`Off`, `On the primary monitor` or `On all monitors`, default `Off`) — the time in green dots, among the stars and behind the cups. It follows the time format in your Windows settings, and it drifts slowly so it can't burn into the screen.
- **Cups in mixed colors** (default `off`) — green, blue, purple, pink, orange and grey ones instead of all green.
- **Scan lines** (default `off`) — the dark lines of an old monitor, sized to fit your screen.
- **One big sky across all monitors (beta)** (default `off`) — joins your monitors into one sky. Everything flies out of the middle of the primary monitor, and a cup that leaves one screen flies on over the next. It needs at least two monitors. It's a beta: monitors with very different pixel sizes won't line up exactly.

| Cups in mixed colors | The clock, with scan lines on |
| :---: | :---: |
| ![Orange, purple, pink, blue, grey and green mugs among the stars](docs/images/2-mixed-colors.png) | ![A big green mug and the time in green dots, both with the dark lines of an old monitor](docs/images/3-clock-and-scan-lines.png) |

![One big sky on three monitors side by side: a mug is halfway from the middle monitor to the left one](docs/images/4-big-sky.png)

### Portable-First Settings

- If `b0r3dFlyingCups.scr` lives in a writable folder (such as a PortableApps folder or Desktop), settings are saved right beside it in `b0r3dFlyingCups.ini`.
- If `b0r3dFlyingCups.scr` is installed in a read-only folder (such as `C:\Windows\System32`), settings automatically fall back to `%LOCALAPPDATA%\b0r3d\FlyingCups\settings.ini`.

## Command-Line Interface

Supports the full Windows `.scr` contract (case-insensitive, with spaces or colons):

```text
b0r3dFlyingCups.scr              Launch fullscreen screensaver
b0r3dFlyingCups.scr /s           Launch fullscreen screensaver
b0r3dFlyingCups.scr /p <HWND>    Render live preview inside parent window handle
b0r3dFlyingCups.scr /p:<HWND>    Render live preview inside parent window handle
b0r3dFlyingCups.scr /c           Open Settings dialog
b0r3dFlyingCups.scr /c:<HWND>    Open Settings dialog parented to window handle
```

## Build it yourself

Nothing to install: `build.cmd` compiles directly with the C# compiler built into Windows (`.NET Framework 4`).

```cmd
build.cmd         builds bin\b0r3dFlyingCups.scr and bin\FlyingCupsTests.exe
build.cmd test    builds both and runs the full test suite
```

## Privacy & Permissions

- Runs as the signed-in user (`asInvoker`), never asks for admin rights.
- Zero network code — never connects to the internet.
- Writes only its own plain-text `.ini` settings file.

## License

MIT License. See [LICENSE](LICENSE).

---

Made by [b0r3d.org](https://b0r3d.org). Ruckus is b0r3d.org's cat.
