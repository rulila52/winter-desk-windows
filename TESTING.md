# Verification — Windows 0.1.0

## Automated

- [x] .NET 10 SDK 10.0.405, Windows 11 (build 26200), x64: C# build succeeded.
- [x] Model tests: branch boundaries and segment fitting; star uniqueness; random ornaments; snowman stages; clamping; independent monitor content; hardware identity vs runtime ID; reconnect and fallback; duplicate identifiers; atomic settings roundtrip; corrupt JSON preserved.
- [x] Offscreen WPF rendering produced visible pixels at 1280×720, 640×960 and 2560×1440. Preview visual inspected. No real desktop windows opened.
- [x] Self-contained win-x64 publish completed; output directory includes runtime.
- [ ] Windows ARM64 and Windows 10 native machine builds / UI.

## Physical acceptance (before a binary release)

- [ ] Open the local EXE; panel and tray are visible. Close the panel, reopen from tray. Re-running stays single-instance.
- [ ] Atmosphere: click, select and drag real desktop icons, open programs, use taskbar/docks; scene remains behind normal windows. Test Win+D, shell restart and virtual desktops.
- [ ] Decorate: choose screen/tool, Start; panel hides and first click edits. Branch boundary: outside clicks do not place ornaments; moving tree requires grabbing a branch; star snaps once; stroke never crosses a gap. Change color, scale, presents, surprise/undo, erase, undress/reset.
- [ ] Play: click snowballs, three clicks near a location build a snowman, gift stars, clear effects.
- [ ] Escape, Alt+Tab, tray, switching apps/monitor, decoration-off and quit restore ordinary mouse input.
- [ ] Above-window deer and greeting preview do not steal focus or block typing/clicks. Greeting lasts ~3.5s, random 4–9 min cadence.
- [ ] Reduced motion stops falling snow, twinkle and deer walking; normal deer remains still. Temporary backdrop is removed when toggle off or quit.
- [ ] Monitor tests: single + dual displays, mixed DPI, portrait/landscape, left-of-primary (negative origin), main/all switching, different composition on each, display removal during editing, replug preserving decoration, change primary and taskbar.
- [ ] Run long idle, suspend/restart, multiple sessions, performance in Task Manager; use Win10 and Win11 separately.
- [ ] Build/install/update/uninstall actual installed copy using provided scripts. Verify no admin, unrelated process and personal data untouched. Startup off by default; enabling is opt-in and works.

## 0.1.1 regression verification

- [x] User ran 0.1.0 on Windows; core gameplay worked, with five polish issues reported.
- [x] x64 self-contained 0.1.1 publish in a separate directory; model, scene/greeting/deer and settings-panel smoke tests all passed.
- [x] Stable visual tree, dependent controls, scroll offset and active tab/tool, without visible windows or live user settings.
- [x] Synthetic WPF CPU command recording (36 frames, 28 effects): baseline 1.28 ms and 725,473 bytes/frame vs optimized 0.62 ms and 142,763 bytes/frame; no real desktop/GPU FPS claim.
- [ ] Real 0.1.1 acceptance: smooth stars/snowballs; greeting drawn as lights; stationary deer faces center; minimize/close to tray and reopen; settings scroll/controls do not jump; test multi-display.
## 0.2.0 regression verification

- [x] Full test.ps1 passed: model tests, x64 publish to out/win-x64-0.2.0, offscreen scene/greeting/deer, multicolor pixel checks and steady/off/reduced/twinkle phases, stable settings panel.
- [x] Old monochrome garland JSON remains compatible; deterministic palette, pulse and new optional flag roundtrip.
- [ ] Physical acceptance: choose Multicolor from Decorate > Lights; paint and reopen; compare Steady, Off, Twinkle and Reduce motion; test the same scenes on macOS, multi-display, Win+D behavior and brightness.
## 0.2.1 regression verification

- [x] Full test.ps1 passed with self-contained output out/win-x64-0.2.1. Static layers remain retained during animated frames, offscreen visuals and panel passed.
- [x] Synthetic CPU command recording: forced full refresh 1.16 ms, 232562 B/frame vs retained 0.27 ms, 98205 B/frame; static refreshes 36 to 0. Not a real GPU/FPS measurement.
- [x] Artem physically tested 0.2.1: fewer jolts, visual quality accepted; occasional stutter remains as known limitation. Further GPU diagnostics and real mixed-display/Windows 10/ARM64 verification are follow-ups.

## 0.2.2 feedback acceptance

Windows model, build, offscreen render benchmark and panel smoke passed. Verify on physical hardware with two monitors including mixed DPI: tray click and external reopen center on pointer monitor and select enabled scene; stop preserves selected screen. Compare snow, gifts, stars and deer with old build; CPU recording benchmark is not compositor FPS proof.


Artem tested the Windows preview and reported a modest improvement, with remaining stutter. Approved releasing this patch; detailed DWM/transparent-overlay profiling remains a follow-up. Physical mixed-DPI multi-monitor, Windows 10 and ARM64 acceptance remain open.

## 0.3.0 native GPU release

- Full GPU preview physically run and accepted by Artem on Windows 11 x64 (25 December 2026). Local diagnostic did not report a GPU fallback. The hidden host tests exercise two hardware-backed native no-redirection HWNDs, independent updates, mode/edit effects, reduced motion, hide/close and cancellation; these do not establish physical display FPS or cross-process click-through.
- Production launch and startup use GPU by default with the normal settings file. `--wpf-renderer` forces the previous renderer; `--gpu-renderer` remains the isolated developer preview (separate settings and no startup changes). Verify the flag policy in the hidden panel test.
- Release script runs Core, hidden GPU host, WPF offscreen and panel regression checks, then tests install/update/removal with isolated user directories; `-PreviousReleaseZip` verifies a genuine previous-version upgrade. No live user installation is modified.
- Remaining manual matrix: Windows 10, ARM64, physical mixed-DPI/multi-monitor edge cases, Explorer restart/virtual desktops and prolonged idle. Win+D limitations remain unchanged. No measured display FPS claim.
Release 0.3.0 packaging: Core model and gesture tests, fresh hidden GPU host, WPF image/deer/greeting and settings-panel smoke tests passed. The verified 0.2.2 ZIP was installed into an isolated user directory, upgraded to 0.3.0, installed again and uninstalled; executable replacement and preserved settings passed. No visible application was launched by automation. A transient process-start access violation before a test report is retried once; a recorded test failure or repeated crash still blocks publication.