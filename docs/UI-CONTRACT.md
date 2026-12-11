# PNG/UI contract v1

Core and UI use .NET 10 / Avalonia 12 / CommunityToolkit.Mvvm. Windows is the acceptance platform; preserve macOS code. This contract is frozen for the Antigravity UI branch. UI must not implement a second animation engine or change provider retrieval.

## Editor

`MonitorViewModel.PetEditor` is the shared `PetEditorViewModel`. Call it on the Avalonia UI thread; file work runs asynchronously. Subscribe to `Changed` for UI refresh/status/busy state; `ResourceChanged` to reload preview; unsubscribe on closing. Call `InitializeAsync()` when opening Pets. Errors are returned in `Status` (methods catch them); disable editing while `IsBusy`.

- `Pets`: observable `PetSummary` collection (Directory, Id, Name, ActionCount, ThumbnailPath, IsReadOnly). Bundled Orbit is read-only. Import its folder to make an editable copy.
- `Resource`: selected `PetResource` with Directory, Manifest, Frames dictionary, Issues. `ActiveDirectory` is the enabled/default character persisted across restarts. Selection and activation are separate.
- `Actions`, `SelectedAction`, `Action` (editable AnimationSpec), `Frames` (FrameInfo Path/Width/Height/HasAlpha), `Issues`, `CanEdit`.
- `SelectPetAsync(directory)`, `SelectAction(name)`, `ActivateAsync()`.
- `ImportFolderAsync(folder)`, `ImportZipAsync(zip)`, `ImportFramesAsync(files,name,action="Idle")` create a character and select it for immediate preview.
- `ReplaceActionAsync(action,files)`, `ImportActionFolderAsync(action,folder)` add a new named action or replace all frames of an existing action.
- `DeleteActionAsync()`, `DeletePetAsync()` reject bundled edits and deletion of the last usable action.
- Edit selected `Action.Fps` (1–60), `Loop`, `Speed` (.1–4), `Scale` (.1–4), `OffsetX/Y` (±2048), `Priority` (0–1000), then `SaveAsync()`. Edit `Resource.Manifest` name, default/fallback state, default FPS/scale, offsets, canvas dimensions likewise.
- `MoveFrameAsync(from,to)` persists frame ordering. Frame paths are relative to Resource.Directory; never use original import paths.
- `ActivePetChanged` is already wired to PetWindow.ReloadPet, including changes to an active character. Do not create another persistence path.

## Preview

Use `AnimationPreview` (an Avalonia Image, transparent, Stretch.Uniform). Add to a bounded, clipped preview host. `await LoadAsync(directory,action)` loads off UI thread, keeps previous image until ready. `SelectAction`, `Pause`, `Resume`, `Restart`, `Seek(index)` (pauses) are provided. `FrameIndex`, `IsPaused`, `CurrentAction`, `Error`, `FrameChanged` support controls and frame counter. Dispose it and unsubscribe when closing/replacing a view. It shares Core.AnimationPlayer with the actual pet. UI must not change AnimationPreview.cs, PetAssets.cs or animation core.

## Monitor, widgets and AI

`MonitorViewModel.Settings` holds persisted settings; `Save()` saves. `PetWindow.Apply()` applies appearance settings. `Updated` announces real metrics changes; `Metrics` is Dictionary<string,MetricValue>, `History` queues and `MetricIds` available sources. All UI subscribers run on UI thread; unsubscribe on close. Null MetricValue.Value means unavailable, never 0. `clock` is a status string. GPU unavailable must remain unavailable.

`WidgetConfig`: Id, Metric, Name, Kind, Enabled, FontSize, Width, Height, Color, Format, RefreshSeconds. `Settings.Widgets` is ordered. Presets remain supported. Height is available for actual pet cards and editor preview. `Settings.CompactMode` is available for compact/expanded presentation. `Settings.Language` can be zh/en; maintain both languages. `SleepAfterSeconds` is configurable (10–86400).

`AiSnapshots[providerId]` exposes last snapshot UpdatedAt/Status/Metrics; `AiRefreshing` contains currently querying providers. `RefreshAi()` remains the only query entry point. Existing AiStatus/AntigravityStatus remain compatible. Use snapshots and current time to show stale (>2×AiSeconds), enabled/configuration flags for unconfigured, refresh set for querying, nonempty numeric metrics for connected; errors must not become zero quota. Show all returned model windows/reset times. CLI configuration stays in Settings.

## Scope

UI may change SettingsWindow.cs (including splitting it into partials), add views/styles/resources, and adjust layout/style/widget rendering in PetWindow.cs. Do not change PetWindow's load, animation, state or interaction logic. Application.cs may only gain style registration. Do not modify Core, Infrastructure, MonitorViewModel, PetEditorViewModel, PetAssets, AnimationPreview, platform adapters, packaging or workflows. Request missing API in the delivery report rather than inventing core services. No fake permanent metrics. No new large dependencies.
