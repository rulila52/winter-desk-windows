# Hardware compositor POC — not a release

Separate worktree from accepted 0.2.2. WPF 0.2.3 failed physical acceptance (slow tray/context menu, loading cursor in settings, low snow/effect FPS), so do not ship it. The stable app and settings are unchanged. This proof uses genuine hardware D3D11 (no WARP fallback), Direct2D, a premultiplied-alpha DXGI flip composition swap chain and DirectComposition (WS_EX_NOREDIRECTIONBITMAP, not WPF layered windows), independent render threads and a separate WinForms UI message loop. Default snow is a retained 8x8 sprite shared by native compositor animations. Test artwork is not the final scene.

Build with a .NET 10 SDK:
    dotnet publish experiments/WinterDesk.GpuProbe/WinterDesk.GpuProbe.csproj -c Release -r win-x64 --self-contained true -o out/gpu-probe

Hidden tests, 4.5s, no desktop windows or real settings:
    .\out\gpu-probe\WinterDesk.GpuProbe.exe --dual
    .\out\gpu-probe\WinterDesk.GpuProbe.exe --dual --draw-snow
    .\out\gpu-probe\WinterDesk.GpuProbe.exe --dual --retained-only --scenario

Explicit physical preview (quit normal Winter Desk first):
    .\out\gpu-probe\WinterDesk.GpuProbe.exe --preview
    .\out\gpu-probe\WinterDesk.GpuProbe.exe --preview --retained-only
    .\out\gpu-probe\WinterDesk.GpuProbe.exe --preview --draw-snow --dual

Open the test menu, move the settings panel, adjust density/pause, then Finish/save diagnostics. These ordinary small test windows are not a desktop layer; do not infer correct cross-process click-through from this. The visible branch uses the frame-latency waitable swap chain and Present(1). The log is "%TEMP%\winter-desk-gpu-probe.txt". GPU submission and UI callback stats do not equal actual DWM presentation FPS.

## Results

Win11 x64 Intel(R) Graphics D3D feature 11_1. Genuine hardware device and actual GPU pixel readback passed in dual 1920x1080 and 1080x1920 surfaces. Hidden high-resolution pacing averaged 16.67ms and p95 17.07-17.13ms with retained snow, CPU draw+submit p95 0.27ms per surface, posted UI queue delay p95 0.45ms. Dynamic snow p95 draw+submit 0.54-0.60ms, UI queue p95 0.40ms. Retained-only scenario submitted one frame, each changed scene four times (density, pause, resume). That scenario had UI queue p95 128ms under concurrent machine activity; repeat attempts interrupted by transient Windows access-violation startup failures also seen with other processes. No DWM physical presentation samples in hidden runs. No visible run by automation.

## Migration and acceptance

1. Preserve WinterDesk.Core settings, normalized geometry, display identities, saves and migration. Introduce a renderer/scene host adapter so stable WPF remains a reversible fallback and GPU is opt-in. Snapshot per-display immutable scene inputs on the controller; bounded latest-state mailbox, no synchronous waits from settings UI to renderer. On startup and monitor/device change pick corresponding adapter; recreate only affected target on resize/DPI/device loss.
2. Keep UI/settings and tray out of rendering loop. Prefer compositor animations for snowfall, light pulse and deer transforms; render static tree/decor/gifts/snowmen once per edit and rebuild only when dirty. Dynamic snowballs/gift splashes can use a small GPU update surface or a waitable flip chain. Windows.UI.Composition is the modern Win10+ API Microsoft recommends; DirectComposition proof establishes viability. No layered-window readback in hot path.
3. Extract interaction/geometry state from SceneView. Reuse shared model behavior for ornament bounds, stroke fitting, drag, snap, erase, snowman stages, gift hit targets. Overlays must remain click-through in passive mode and never activate, with explicit selected-monitor editing and Play input only. Test cross-process mouse and foreground behavior with real desktop/ordinary apps. No global input hooks, Explorer mutation, shell injection or wallpaper/file changes.
4. Preserve above-window deer/greeting independently; optional topmost visual never blocks input, works across virtual desktops. Match Reduced motion (static deer faces center; snow off; steady lights/Off unaffected), backdrop visibility; keep duration/cadence and no persistent interaction. Profile mixed-refresh monitors separately; do not let an occluded/slower target block other displays.
5. Tests before production: legacy save roundtrip and reset/undo; tree scale/move and branch boundary, drag/release/erase, multicolor/tinsel and every light mode; greeting transparent corners/pixels, snowman stages, snowball trajectory/expiry and burst/clear; independent multi-display composition/monitor identity and reconnect. Verify mouse/pointer display panel, Escape/Alt+Tab/focus loss, hide/quit/tray startup, Windows 10/11 and x64/ARM64, mixed DPI/origins/portrait, monitor unplug/replug mid-edit, Win+D, suspend and device loss. Run offscreen visual parity snapshots and hardware pixel tests, then actual user acceptance of p95 frame timing and tray/menu responsiveness at identical density/composition. Public release only after acceptance; fallback remains available.

References:
- https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/using-the-visual-layer-with-win32
- https://learn.microsoft.com/en-us/windows/win32/directcomp/architecture-and-components
- https://learn.microsoft.com/en-us/windows/win32/directcomp/animation
- https://learn.microsoft.com/en-us/windows/win32/directcomp/composition-surface
- https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/dxgi-flip-model
- https://learn.microsoft.com/en-us/windows/uwp/gaming/reduce-latency-with-dxgi-1-3-swap-chains
- https://github.com/amerkoleci/Vortice.Windows

## Original scene workload follow-up

The optional --winter-scene mode links the existing Art and WinterDesk.Core rather than using representative circles. Shared SceneLayout is now used by both fallback and native prototype; core tests verify portrait/landscape fit and normalized/tree pixel roundtrips. Original tree, tinsel, ornaments, garlands, gifts, snowman, bounded 61-pose deer and star sprites are baked offscreen once (68 textures/display). WPF here is only an asset rasterizer, never a desktop renderer nor a per-frame drawing engine. The GPU layers render the texture atlas and light pulses; snow runs in native retained compositor visuals. Left-click a test window to throw snowballs, right-click for gift bursts. This is still a controlled test window rather than desktop overlay; real editing/input/monitor lifecycle integration is next.

    dotnet publish experiments/WinterDesk.GpuProbe/WinterDesk.GpuProbe.csproj -c Release -r win-x64 --self-contained true -o out/gpu-scene-preview
    .\out\gpu-scene-preview\WinterDesk.GpuProbe.exe --dual --winter-scene
    .\out\gpu-scene-preview\WinterDesk.GpuProbe.exe --preview --winter-scene

Original-workload hidden dual 1920x1080 and 1080x1920: GPU alpha/tree pixel readback PASS, 68 assets uploaded once each, 544 accepted submissions per surface over about 9 seconds. Mean frame intervals 16.72-16.73ms, p95 17.05-17.07ms, draw+submit p95 0.50/0.54ms, posted UI queue p95 0.65ms. This is not physical DWM FPS. Core test and stable WPF fallback publish/offscreen smoke/panel tests all passed. Keep the prior gpu-probe directory unchanged during user testing.

## Interaction parity and asynchronous editable GPU scene

Both WPF fallback and GPU controlled test-window hosts now use SceneInteraction in WinterDesk.Core for exact branch and hit-target rules, ornament drag, tree move, star snapping, multicolor/tinsel stroke, erase, gifts, snowballs and snowman stages. Core regression tests cover passive mode, outside branch rejection, interrupted stroke, finish/capture reset, disabled gifts, and erase. GPU test host uses independent per-window compositions, tool/mode/color selectors, lights, presents/backdrop/reindeer/reduce-motion, Surprise/Undress/Reset/Undo and Clear effects. Right click is a diagnostic burst shortcut in Play only; proper gift tool follows the original hit target. This does not save to real Winter Desk data or yet implement the real desktop shell/tray lifecycle.

A bounded latest-state mailbox transfers scene copies, not mutable UI-owned state. A dedicated STA worker bakes dirty static art into CPU pixels and publishes only the latest completed job; the GPU worker uploads/adopts two textures while rendering existing ones, rather than blocking its frame loop on WPF asset generation. Use:
    dotnet publish experiments/WinterDesk.GpuProbe/WinterDesk.GpuProbe.csproj -c Release -r win-x64 --self-contained true -o out/gpu-interaction-preview
    .\out\gpu-interaction-preview\WinterDesk.GpuProbe.exe --dual --winter-scene --scenario
    .\out\gpu-interaction-preview\WinterDesk.GpuProbe.exe --preview --winter-scene

Full Core interaction/layout/model tests and original WPF fallback publish/offscreen smoke/panel tests PASS. Hardware hidden two-display edit scenario PASS after a transient no-log startup failure: NVIDIA GeForce RTX 5060 Laptop GPU level 11_1, 555 accepted submissions each, mean 16.70ms and p95 17.11/17.09ms; draw+submit p95 0.58/0.57ms; posted UI queue p95 0.76ms. Editable display got 1 static request/adoption and 70 uploaded textures, untouched display got 0/0 and 68 uploads; both retained snow density/pause/resume and real GPU tree/alpha readback passed. No physical display FPS claim. GPU uploads, actual cross-process passive hit-testing, topology/DPI/device loss and full desktop/tray/settings persistence still need production integration/acceptance.

## Actual desktop host integration (experimental, full preview not accepted)

The user physically confirmed the small native GPU preview was very smooth. The native backend has therefore been integrated behind the opt-in flag in the existing application/controller rather than replacing the released renderer. The GPU path is per-monitor native no-redirection HWND, real stable tray and settings controls, shared input model and DPI transform, hardware adapter chosen by target monitor, independent waitable DXGI worker; original WPF backend remains available and is used automatically on an individual display if the GPU worker fails. Above-window deer and static greeting still use the small established floating windows; they have not been ported to compositor-native animation yet.

The integrated source compiled cleanly with .NET SDK 10.0.405. A new hidden GPU host test and DPI roundtrip tests were added and compiled; running them and self-contained publish are pending because the local Windows executor repeatedly terminated dotnet/csc.exe with 0xC0000005 before tests could run. A single isolated rebuild without build servers, single-node, UseSharedCompilation=false failed in csc.exe too. Do not mark the full host physically tested or release it. Earlier interactive GPU preview and stable fallback tests passed.

When host is healthy:

    dotnet run --project tests/WinterDesk.Tests/WinterDesk.Tests.csproj -c Release
    dotnet publish src/WinterDesk/WinterDesk.csproj -c Release -r win-x64 --self-contained true -o out/gpu-full-preview
    .\out\gpu-full-preview\WinterDesk.exe --gpu-host-smoke-test
    .\out\gpu-full-preview\WinterDesk.exe --smoke-test
    .\out\gpu-full-preview\WinterDesk.exe --panel-smoke-test

The hidden GPU host smoke creates real hidden HWNDs and tests hardware initialization, one-scene update independent of another, effects, reduced motion, hide/close/cancel. It does not show real desktop layers or prove external mouse pass-through. If all pass, quit any running stable instance from the tray, then opt in explicitly:

    .\out\gpu-full-preview\WinterDesk.exe --gpu-renderer

Alternatively, the locally compiled framework-dependent DLL can run with a .NET 10 SDK/runtime including Microsoft.WindowsDesktop.App. Test --gpu-host-smoke-test first and inspect "%TEMP%\winter-desk-gpu-host-smoke.txt"; only continue on PASS. GPU preview uses a separate gpu-preview-settings.json copied from stable settings if present; never overwrites stable settings.json and disables modification of startup registration. Use Quit in the existing tray/menu, or launch without --gpu-renderer to return to WPF (only after quitting). If GPU initialization fails, inspect "%TEMP%\winter-desk-gpu-error.txt".

Before considering a full release, user must verify physical fullscreen animation and external desktop icon/window click-through, secondary/negative-origin/mixed-DPI displays, scope/main/all changes, window reopening from pointer screen, selected-screen-only edit/play, Escape, Alt+Tab, focus loss, settings hide/quit/tray, backdrop/presents/all tools and saves, existing above deer/greeting click-through, Win+D, device loss/reconnect. If passive native hit-testing fails, disable/quit via the tray immediately; no fullscreen preview should become the default before correct click-through is demonstrated. No unsupported Explorer injection or global input hook.


## 0.3.0 status (25 December 2026)

Historical prototype stages above are superseded. The full integrated preview was physically accepted by the owner; Release 0.3.0 enables the GPU renderer by default with the normal saved settings. The legacy renderer can be forced with --wpf-renderer. The full packaging and hidden checks passed. The --gpu-renderer flag is still an isolated developer preview only.
