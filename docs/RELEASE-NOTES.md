# DesktopPet Monitor v0.3.0

Move the pointer over the pet to open a compact monitoring dashboard. Move away to hide it or pin it from the toolbar. The transparent companion stays in place while the dashboard shows or hides.

- Codex and Antigravity quota rings display 5-hour and weekly windows as 120° and 240° segments. A single available window uses the full ring. Each model group has its own readout and reset countdown.
- Redesigned dashboard, Settings, Widgets, and PNG studio with light and dark themes, English and bilingual labels, and responsive layouts.
- Shared PNG animation frames are decoded on demand. Older character packs with `states` and `canvasSize` can be imported directly. User character files are kept independently of app updates.
- Settings preserves the configurable widget presets, rule editing, import and hot replacement workflows.

Windows x64 and macOS ARM64 packages are self-contained. Both are unsigned and the macOS package is not notarized. macOS-specific desktop behavior remains pending manual verification.

Windows verification included 50 automated tests, native dashboard checks, all settings pages, real official CLI reads, legacy ZIP migration, character-switching and preview cycles, and a 30-minute background run. See `docs/ACCEPTANCE.md` for results and scope.
