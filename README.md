# b0r3d Flying Cups

A standalone, zero-dependency native Windows screensaver (`b0r3dFlyingCups.scr`) bringing the classic **b0r3d 95** Flying Cups & Starfield straight to your desktop.

Version 1.0, for Windows 10 and 11 (high-DPI & multi-monitor ready). Made by [b0r3d.org](https://b0r3d.org).

## Getting it & Installing

1. Download **`b0r3dFlyingCups.scr`** from the Releases page (or build it yourself below). It's a single self-contained file with all art embedded — no installer or runtime needed.
2. Right-click **`b0r3dFlyingCups.scr`** in File Explorer:
   - Click **Test** to launch it fullscreen right away (move the mouse or press any key to exit).
   - Click **Configure** to open the Settings dialog with a live preview.
   - Click **Install** to select it in Windows **Screen Saver Settings** (you can also copy `b0r3dFlyingCups.scr` into `C:\Windows\System32` so it stays permanently listed in the Screen Saver dropdown).
3. Windows SmartScreen may show **"Windows protected your PC"** because this open-source binary isn't code-signed: click **More info**, then **Run anyway**. You can check `b0r3dFlyingCups.scr.sha256` or build it locally from source.

## Features & Settings

Open **Configure** (or click **Settings…** in Windows Screen Saver Settings) to tune the simulation with a live mini-preview:

- **Flying Cups** (`1–20`, default `7`) — number of b0r3d coffee mugs flying through space.
- **Speed** (`25%–250%`, default `100%`) — warp speed of both stars and mugs, delta-time normalized so 60 Hz, 144 Hz, and 240 Hz monitors run identically.
- **Star Density** (`0%–200%`, default `100%`) — density of the 3D streaking starfield.
- **Cup Size** (`50%–180%`, default `100%`) — perspective scale of the mugs.
- **Spin cups** (default `on`) — gently rotates each mug as it flies past.
- **Monitors** (`All monitors` or `Primary monitor only`, default `All monitors`) — spans every connected monitor in native physical pixels (`PerMonitorV2` DPI aware).
- **Rare Ruckus cameo** (default `off`) — enables an occasional deep-space cameo by Ruckus (~once every 45 seconds).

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
