# Winter Desk for Windows

A tiny native Windows desktop winter playground, ported from the macOS Winter Desk to C# with native DirectComposition/Direct2D GPU scenes and a WPF settings panel. Decorate a Christmas tree, let snow fall, toss snowballs and open presents without changing the wallpaper or the real desktop files.

## Local trial (no installation)

Windows builds target .NET 10 LTS and are self-contained. For a ready-to-install x64 release, download the ZIP from GitHub Releases, extract all files, and double-click Install.cmd. Quit the old preview from its tray first. No SDK or administrator rights are needed. Uninstall.cmd removes the installed app and its shortcut, keeping personal decorations. The binary is unsigned and Windows may display a publisher warning.

1. Open a terminal in the project directory.
2. Install a **local** SDK if you do not already have .NET 10 SDK: `powershell -ExecutionPolicy Bypass -File .\setup-sdk.ps1`. No system SDK is modified.
3. Build only: `powershell -ExecutionPolicy Bypass -File .\build.ps1`.
4. Launch `out\win-x64\WinterDesk.exe` or `powershell -ExecutionPolicy Bypass -File .\run.ps1`. Keep the entire output directory; the EXE is not a single-file bundle. GPU is the default; quit and launch with `--wpf-renderer` to force the previous renderer if needed. The `--gpu-renderer` flag is for the isolated development preview only.
5. Quit from the snowflake tray icon or the panel.

Windows 11 x64 is the local build platform. The API target also accommodates Windows 10 and ARM64 (`-Runtime win-arm64`), but actual Windows 10 and ARM64 UI acceptance is still pending. Microsoft supports specific Windows versions/editions according to its [.NET platform policy](https://dotnet.microsoft.com/en-us/platform/support/policy) and [Windows installation requirements](https://learn.microsoft.com/en-us/dotnet/core/install/windows).

## Modes

- **Atmosphere** is click-through. Select the main or all displays; each remembers its own composition. Snow, density, light mode (off/steady/twinkle), temporary winter backdrop, optional deer on the desktop or above ordinary windows, random Christmas greeting every 4–9 minutes, preview and Reduce motion.
- **Decorate**: select a display, tool and color, then Start on desktop. For best results, expose the desktop before starting. During this explicit interaction only the selected monitor's scene accepts input. Ornaments and strokes stay inside the actual branches; stars snap to the top. In Lights, choose a color or Multicolor for repeating ruby, gold, green, ice and pearl bulbs. Twinkle uses soft staggered pulses; reduced motion is steady and Off disables glow. Move tree, erase, resize, presents, Surprise me, Undress, Reset and Undo.
- **Play**: throw snowballs, build snowmen by clicking close to the same point three times, or click presents to release stars. Clear transient effects without removing the snowmen.
- **Finish**: Escape, switching to another app, display reconfiguration, closing the active mode via tray, or turning decorations off restores click-through. Active interaction is never saved.

The snowflake tray icon toggles the settings panel with a left click. Reopening on a different display moves the panel to the pointer display and selects that scene when enabled. Its menu opens or hides settings, finishes interaction, toggles decorations and quits. Closing or minimizing the panel keeps the passive scene running; choose Quit to exit. If Windows hides the icon, look under the notification-area overflow arrow. Opt-in Start with Windows is quiet and user-specific.

## Native window behavior and limits

A native GPU-composited per-monitor-DPI scene exists for each enabled display (with automatic WPF fallback), placed in the monitor working area using native pixel coordinates. Passive desktop layers use native bottom z-order, tool-window, click-through and no-activation flags; they never mutate Explorer, change its internals, capture input globally or install hooks. A separate small optional topmost window is used for the deer, and a temporary topmost window for greetings. Both are click-through and nonactivating. The backdrop is a translucent optional illustration, not a system wallpaper replacement.

Win+D (Show Desktop) may hide our ordinary window layers; we do not bypass it or inject into Explorer. The winter backdrop is deliberately translucent. Windows Explorer shell z-order, mouse passthrough to desktop icons, virtual-desktop behavior, fullscreen windows, mixed-DPI physical screens, projector reconnect and Windows 10 still need real use verification. No unsupported Explorer WorkerW message or desktop shell injection is used. The full GPU preview was physically accepted on Windows 11 x64; the detailed mixed-display/Windows 10 and ARM64 matrix remains open.

Settings are stored under `%LOCALAPPDATA%\WinterDesk\settings.json`, with atomic replacement, previous-file backup, corrupt JSON preservation and per-display hardware-interface IDs (fallback to runtime IDs only when hardware identifiers are unavailable/ambiguous). Monitor disconnect never deletes its saved composition. The preference falls back to the main display while the desired screen is missing.

## Install / update / remove

- `powershell -ExecutionPolicy Bypass -File .\install.ps1` copies an already built self-contained app into your user Programs folder with a Start menu shortcut; use `-Launch` to launch it immediately.
- `powershell -ExecutionPolicy Bypass -File .\update.ps1` fast-forwards the Git checkout if there are no tracked edits, rebuilds and installs.
- `powershell -ExecutionPolicy Bypass -File .\uninstall.ps1` removes only the marked installation, own Start menu entry and matching autorun; personal compositions remain.

## Development

`powershell -ExecutionPolicy Bypass -File .\test.ps1` runs pure model tests, creates a self-contained executable and performs hidden hardware GPU-host, scene/greeting/deer and settings-panel offscreen tests without creating visible desktop windows. Use -OutputDirectory to test a separate output directory while keeping an older local build untouched. The preview PNG appears at `out\preview.png`. See TESTING.md for manual acceptance. Run `powershell -File .\release.ps1` to build, test, package and verify a clean versioned x64 ZIP (including an isolated install/update/uninstall test); pass `-PreviousReleaseZip <path-to-previous-zip>` to exercise an actual upgrade. Windows 11 x64 GPU preview accepted by the owner; Windows 10 and ARM64 physical testing still pending.
