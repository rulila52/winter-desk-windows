# Project rules

- Native Windows desktop; use documented WPF/Win32 APIs. No Explorer mutation, shell injection, global input capture, filesystem/wallpaper changes for visual effects.
- Atmosphere and all above-window effects must pass clicks and never activate. Interaction is explicit and limited to the selected display. Escape, app switch, display reconfiguration and quit restore ordinary input.
- Per-display JSON uses normalized coordinates, independent scenes; preserve disconnected monitor saves. Never persist active interaction.
- Use supported .NET LTS; keep SDK, runtime output, test preview and binaries out of git. No binary release until physical acceptance.
- Update README, TESTING, CHANGELOG and private project notes; SemVer; verify build and tests before release.
