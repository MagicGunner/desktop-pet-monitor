# UI delivery — Codex implementation after Antigravity quota exhaustion

## Design

Deep navy / neutral light surfaces, cyan accents, moderate corners and consistent card padding. Settings use wrapping top navigation and a fixed Save footer. Pets and Widgets use three columns that wrap into stacked cards when the window narrows (1120×820 default, 640×500 minimum). Native Fluent controls retain keyboard interaction and DPI scaling. Pet image remains transparent; monitor cards support compact presentation and light/dark colors.

## Implementation

- SettingsWindow.cs: retained General, Rules and About behaviors, language preference, theme switch, idle sleep, startup, fixed save feedback.
- SettingsWindow.Shell.cs: shared card layout, wrapping navigation, scroll container, asynchronous buttons and clipboard paths.
- SettingsWindow.Pets.cs: character cards, current/default indication, static thumbnails, character folder/ZIP/multiple PNG imports, action folder/files add/replace/delete, shared animation preview, FPS/loop/speed/scale/offset/priority, default/fallback, frame selection/reorder, activation and deletion.
- SettingsWindow.Monitor.cs: actual metric preview, component order/drag, size/font/color/format/visibility and presets; CLI selection and real AI snapshot status/windows/reset countdowns.
- PetWindow.cs: monitor cards, compact toggle, light/dark appearance. Animation/load/state code retained.

## Verification

`dotnet build DesktopPetMonitor.sln`: pass, 0 warnings, 0 errors.
`dotnet test DesktopPetMonitor.sln --no-build`: pass, 25/25 on frozen UI baseline.
No changes to Core, Infrastructure, providers, preview engine or platform adapters.

Windows visual inspection and screenshots are delegated to the integrating Codex agent to avoid two agents controlling the same desktop. These are **NotRun in this UI worktree**: small/large window visual acceptance, theme switching visual acceptance, language visual acceptance, native picker end-to-end screenshots. macOS manual behavior remains pending verification.

The user's original Antigravity assignment was explicitly reassigned to Codex after official CLI quota exhaustion. This implementation is not represented as an Antigravity deliverable.

## Visual acceptance follow-up

- Replaced loose full-width General controls with responsive appearance/interaction/performance/startup groups and compact labeled numeric rows.
- Added selected navigation state and spacing. Cards use AdaptiveColumns to fill available width with 1/2/3 columns.
- General, Rules and About use the language selector; About reads assembly version.
- Frame list sits beneath preview. Button labels wrap; property controls are compact.
- Widgets restore editable metric source and show actual history sparkline, fitted width and configured dimensions.
- AI states have distinct icons/colors; thumbnails use the integrating core's bounded LoadThumbnail API.
- Save all on Pets awaits the resource save and respects LastOperationSucceeded before reporting success.

This follow-up depends on the integrating core's PetAssets.LoadThumbnail and PetEditorViewModel.LastOperationSucceeded APIs. GUI verification remains with the integrating agent.

## Integrating Codex acceptance

All UI commits were independently inspected before integration: 5fbba690, f4e3f758 and b74a5b4e. The integration adds bounded shared thumbnails, active-card refresh, Save-all result handling, long-label wrapping, light-theme value contrast and window stacking fixes.

Final Windows integration: 33 automated tests pass; build has zero warnings/errors. Real GUI checks cover ZIP import with a damaged frame, immediate animation preview, action-folder replacement without recompilation, FPS persistence, single-frame inspection, frame reordering, restart restoration, live Widgets, official quota display and explicit CLI failure. Dark/light and language switching, 640×500, standard window and maximize/restore were exercised. Screenshots are in docs/screenshots/v0.2. macOS manual validation remains pending; native automated builds remain configured and passing.

Additional DPI settings, multi-monitor long-running behavior and OS startup reboot validation were not run. See ACCEPTANCE.md for precise scope.
