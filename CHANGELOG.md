# Changelog

## 0.3.0 - 25.12.2026

- Replaced the full-screen desktop scene renderer with native GPU compositing for substantially smoother snowfall, animations and interactive effects.
- Retained desktop interaction modes, independent per-display decorations, tray controls and existing saved compositions; automatically falls back to the previous WPF renderer on GPU failure.
- Verified native GPU host lifecycle and packaged install, update and removal. Windows 11 x64 preview personally accepted by the project owner.

## 0.2.2 - 25.12.2026

- Fix uninstall when no startup entry is present.

- Open settings on the monitor of the pointer when launched from the tray or reopened, selecting that scene when enabled; preserve selection when finishing interaction.
- Lower animation dispatcher priority, limit snow-layer redraws while maintaining elapsed-time motion, and avoid reordering the floating reindeer window on every movement.

## 0.2.1 - 25.12.2026

- Split static and animated visuals into retained layers; move periodic monitor discovery off the animation dispatcher and improve frame timing without reducing particle counts. Added a self-contained x64 release ZIP with install/update/uninstall scripts.

## 0.2.0 - 25.12.2026 (Windows source preview)

- Added multicolor garlands and softer, more visible phased twinkling shared with the macOS design; preserved existing saved colors, tinsel and reduced motion.

## 0.1.1 - 25.12.2026 (Windows source preview)

- Optimized effects; added a frame-free garland greeting and corrected deer direction.
- Stabilized settings and improved tray behavior.

## 0.1.0 — 25.12.2026 (Windows source preview)

- Ported the Winter Desk macOS design to native C# / WPF for Windows.
- Added independent per-display compositions, main/all screen selection, safe mode exits, ornaments/garlands, gifts, snowballs, snowmen, and surprise/undo.
- Added snowfall, light modes, temporary backdrop, optional wandering deer, above-window effects, periodic greeting, startup toggle and tray controls.
- Added local SDK setup, self-contained build, install/update/uninstall scripts, model and offscreen WPF tests. Physical Windows interaction still requires acceptance.
