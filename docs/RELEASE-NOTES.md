# DesktopPet Monitor v0.2.0

Import transparent PNG sequences from Gemini directly, preview immediately, and use them as a desktop character without rebuilding the application.

- Character folders, action folders, multiple PNG files and ZIP packs; independent user-library copies and multiple characters.
- Add, replace, delete and reorder actions/frames; versioned compatible pet.json with per-action FPS, loop, speed, scale, offsets and priority.
- Shared nonblocking animation player, pause/resume/restart/single-frame inspection, fallback actions and persistent character selection.
- Natural frame sorting, alpha preservation, mixed-size fitting and damaged-frame isolation; bounded decoding including narrow/tall images.
- Refreshed dark/light settings, English or bilingual Chinese/English, responsive cards, character studio, live widget editor and clear AI connection states.
- Real CPU/memory/network data and official Codex/Antigravity quota windows; missing data is never invented as zero.

Validated on Windows with 33 automated tests, native import/hot-replacement/restart checks and actual UI screenshots. Windows x64 and macOS ARM64 self-contained packages are built and tested on native GitHub runners. macOS-specific manual desktop behavior remains pending verification under the agreed Windows-priority acceptance policy.

Unsigned Windows/macOS packages; no Apple notarization. GPU/temperature remain explicitly unavailable where unsupported. External AI task lifecycle subscriptions and GIF/WebP animation are not implemented. User images, credentials, quota snapshots and local settings are not bundled.

See docs/PNG-CHARACTERS.md and docs/ACCEPTANCE.md for instructions, evidence and limits.
