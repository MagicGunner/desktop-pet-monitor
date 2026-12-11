# DesktopPet Monitor v0.1.0

First Windows-priority release with macOS ARM64 automated builds.

- Transparent draggable pet, PNG sequences, static image import and multiple characters.
- Real CPU, memory and network monitoring; unavailable GPU/temperature metrics are explicit.
- Configurable widgets, visualizations, sorting, appearance and saved layout presets.
- Official read-only Codex and Antigravity quota providers, reset countdowns and offline states.
- Local threshold rules, priorities, quiet hours and reminders; tray access and persistent settings.
- Self-contained Windows x64 ZIP and macOS ARM64 `.app` ZIP, built on native GitHub runners.

Windows UI and automated tests were exercised. macOS-specific desktop behavior remains
**pending verification**, as agreed for this release. No Apple signing or notarization.
GIF/WebP animation and external AI task lifecycle subscriptions are not implemented;
use PNG frames and the supported quota metrics. No quota data or user assets are bundled.

See README and docs/ACCEPTANCE.md for configuration, evidence and limits.
