# DesktopPet Monitor v0.3.0 · Antigravity UI

Implement the presentation changes in the isolated `antigravity/hover-dashboard-ui` worktree. Start from the committed core shown by `git log -1`. Keep the existing Avalonia, MVVM and platform support. Work in this checkout and deliver a separate commit for Codex review.

## UI scope

Use a modern dark theme and maintain an equally readable light theme. Keep the character transparent and small. Use restrained blue and teal accents, consistent card spacing, clear typography and compact controls. Support English and bilingual Chinese/English, keyboard focus, small settings windows and vertical scrolling.

| Surface | Required design and behavior |
| --- | --- |
| Desktop pet and dashboard | Independent pet and panel windows. Keep the desktop pet's bounds stable. Dashboard is hidden at startup by default, reveals beside the character, stays open when pointed at, supports refresh/settings/pin, and scrolls with many widgets. Style CPU and memory as compact cards. |
| AI ring | One ring per model group. Start at twelve o'clock clockwise. 5h gets 120° and Weekly 240°, each filled using its own remaining quota. A single valid window uses 360°. Keep the neutral track, fine dividers, legible percent and reset time. Distinguish unavailable, actual 0%, login required, unsupported, querying and stale cached data. |
| Pets / animation studio | Keep thumbnails, role switching, action list, PNG folders/ZIP/files, replace/delete, playback/seek/frame order, FPS, loop, speed, scale and offset. Improve visual hierarchy and responsive layout. |
| Widgets | Available widgets, actual live preview and selected properties. Keep drag/reorder, add/remove, presets/reset, dimensions, labels, colours, font, format, visibility, and all quota gauge options. |
| AI settings | Keep executable browse/copy, enable, interval, last query, model group separation and manual refresh. Display failed query separately from cached values. |
| General / Rules | Keep hover enable, hide delay, side, pin, width, compact mode and background refresh. Keep rule priorities, quiet hours, existing startup/tray and theme/language settings. |

## Shared contracts

- `DashboardWindow` owns a separate, non-activating panel. `PetWindow` owns pointer enter/leave, delay, pin, click-through conflict handling, visibility and anchor. Preserve `Configure`, `Reveal`, `Reposition`, `SetStatus`, `UpdatePin` and disposal.
- `MonitorViewModel` exposes `Metrics`, `History`, `AiSnapshots`, `AiRefreshing`, `Updated`, `QuotaWindows(providerId, now)` and `QuotaWindows(widget, now)`. Use `RefreshAi` for explicitly requested refresh. Hover uses the existing rate-limited `RefreshAiIfDue`. Observe data separately from running a query.
- `QuotaWindow` supplies identity, duration, real nullable remaining percent, reset time, last success and status. Use `QuotaRing.Select` for rendered angles and `QuotaWindow.Countdown` for countdown. The existing `QuotaGaugeView` is the visual adapter shared by dashboard and settings. Use actual Provider data and leave unavailable values nullable.
- `WidgetConfig` contains `RingMode`, `QuotaGroupId`, percentage/countdown/title flags, diameter, thickness, threshold and existing widget properties. Save through the existing ViewModel.
- Keep `PetEditorViewModel` and `AnimationPreview` public contracts. The preview and desktop renderer already share frame leases. UI code must dispose previews when the page or settings window is closed.

## Checkout boundaries and acceptance

Edit presentation files under `src/DesktopPet.App` and UI documentation/screenshots only. Leave Core, Infrastructure, Provider transport, animation resource code, workflow files and release state to Codex. Use bundled Orbit or synthetic fixtures in screenshots. Avoid account figures, secrets, local paths and private characters in tracked artifacts.

Run `dotnet test -c Release` and open the actual Windows app. Verify default hidden panel, pointer transfer, delay, pin, settings and overlay bounds, provider failure display, real or explicitly labelled fixture gauges, light/dark, English/bilingual layout and 640×500/maximised settings. Mark unrun cases. Deliver a design note, modified-file list, screenshots, build/test evidence, commit ID and remaining issues. Leave merge and publication for Codex.

Open this isolated checkout in Antigravity and give it the prompt: “Read docs/tasks/ANTIGRAVITY-UI.md. Implement the UI work, verify it and commit the changes on this branch.”
