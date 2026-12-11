# DesktopPet Monitor — Antigravity UI Delivery Report

- **Branch**: `antigravity/hover-dashboard-ui`
- **Base Commit**: `5c512a6`
- **Platform Tested**: Windows (150% High-DPI display, .NET 10, Avalonia 12.2.1)
- **macOS Status**: Cross-platform code and Avalonia/DIP layout preserved; macOS desktop-specific behavior remains `NotRun` (pending macOS manual verification).

---

## 1. UI Design Overview

- **Theme System (`UiTheme.cs`)**:
  - Default **Dark** slate-navy surface hierarchy (`#0B111B` window canvas, `#131C2B` cards with `#223047` borders, `#1A2538` elevated sub-cards) and crisp **Light** theme (`#F1F5F9` canvas, `#FFFFFF` cards with `#DCE4EF` borders).
  - **Cyan / Azure** (`#0EA5E9` / `#38BDF8`) primary accent, **Teal** (`#2DD4BF` / `#0D9488`) for 5h quota arcs, **Indigo** (`#818CF8` / `#4F46E5`) for Weekly quota arcs, **Amber** (`#F59E0B`) for low-quota warnings & stale indicators, **Coral/Red** (`#F87171` / `#DC2626`) for failures.
  - Registered global Avalonia `ThemeDictionaries` and Fluent `ContentPresenter` hover/pressed styles in `Application.cs` (zero external UI library dependencies).
  - All brushes are pre-allocated immutable `ImmutableSolidColorBrush` instances (`UiPalette` + `UiTheme.ResolveMetricBrush` cache), eliminating per-frame `Brush.Parse` allocations.

- **AI Quota Ring Gauge (`QuotaGaugeView.cs` — Core Task B)**:
  - **1/3 (120°) + 2/3 (240°) Segmented Ring** when both 5h (`300m`) and Weekly (`10080m`) windows exist:
    - Starts at 12 o'clock (`-90°`), clockwise.
    - 5h occupies the fixed `120°` track (`-90°` → `+30°`), filled proportionally (`120° × remaining% / 100`, e.g., 60% = `72°`).
    - Weekly occupies the fixed `240°` track (`+30°` → `+270°`), filled proportionally (`240° × remaining% / 100`, e.g., 40% = `96°`).
    - Each segment renders its own tinted unfilled track plus crisp radial divider cuts at `-90°` and `+30°`.
  - **Single-Window 360° Full Ring**: When only one window is available (e.g., Weekly-only or `QuotaRingMode.FullRing`), automatically renders a full 360° track without leaving an empty 1/3 gap, and displays the percentage prominently inside the ring center.
  - **Failure / Unavailable / Unconfigured States**: Never shows fake `0%`. Renders a dashed empty ring with `—` in the center and a color-coded status pill (`Connected`, `Querying…`, `Stale`, `Sign in to CLI`, `Unavailable`, `Not configured`, `Waiting`).
  - **Per-Model-Group Separation**: Antigravity groups (e.g., `Gemini Models`, `Claude & GPT`) render in independent sub-cards so quotas across model groups are never merged.
  - **Zero-Idle-Cost Animation**: Smooth 220ms cubic ease-out arc transitions run only when fill values change while attached & visible; the timer stops immediately on completion or detachment.

- **Hover Dashboard & Pet Notifications (`DashboardWindow.cs`, `PetWindow.cs`)**:
  - Reuses Codex's existing hover state machine in `PetWindow` without duplicating window policy.
  - Compact floating header with status indicator, live update timestamp, and 3 crisp DPI-independent vector icon buttons (Refresh AI, Pin/Unpin with cyan active state, Settings).
  - Compact horizontal `Metric Name | Value` cards for CPU, Memory (with rounded progress bar), Sparkline, Countdown, and Time.
  - Supports 320px default width and 280px compact mode, vertical scrolling when needed, automatic screen-edge clamping, and retains cached metrics while hidden (countdown timer stops when hidden).
  - Refined `PetWindow.Notify()` in-app notification toast with theme-aware rounded surface and accent border.

- **Settings Window (`SettingsWindow.Shell.cs`, `SettingsWindow.cs`)**:
  - Header bar with quick **Theme** (`Light` / `Dark`) and **Language** (`中文 / EN` / `EN`) toggle pills plus a pill navigation strip (`General`, `Pets`, `Widgets`, `AI`, `Rules`, `About`) and a fixed bottom footer with semantic status feedback and primary `Save all` CTA.
  - Responsive `AdaptiveColumns` layout verified at `1120×820` and `640×500` with zero text overflow or overlapping controls.
  - Compact toggle rows (`ToggleSwitch`), aligned numeric rows, copyable data/resource paths with clipboard feedback.

- **PNG Sequence Animation Studio (`SettingsWindow.Pets.cs`)**:
  - Compact horizontal character cards with async bounded thumbnails (`PetAssets.LoadThumbnail`), active/built-in badges, and selected highlight border.
  - Discoverable import actions for Character Folder, ZIP Pack, and Multi-PNG creation.
  - Transparent checkerboard stage hosting shared `AnimationPreview`, one-click action pills (`Idle`, `Walk`, `Sleep`, `Thinking`, `Working`, `Happy`, `Warning`, `Interaction`, custom actions), uniform monochrome transport buttons (`Play`, `Pause`, `Restart`), live frame counter, resource issues banner, single-frame inspection list, frame reordering (`↑` / `↓`), action add/replace/delete, and editable character/action properties.
  - All subscriptions, preview instances, and thumbnails are disposed on page switch and window close.

- **Widgets Visual Editor & AI Settings (`SettingsWindow.Monitor.cs`)**:
  - 3-column responsive editor: Available Metrics & draggable/sortable Widget List (left), simulated Hover Dashboard Live Preview bound to real `vm.Metrics` / `vm.History` / `QuotaGaugeView` (center), and Widget Properties with color swatches + dedicated AI Quota Ring visual settings (right), plus bottom Layout Presets card.
  - **Performance optimization**: Separated structural `RebuildPreview()` from lightweight in-place `UpdatePreviewValues()` so 1-second metric ticks never recreate the preview control tree.
  - AI Settings page with polling interval, background polling toggle, manual refresh button, per-provider status badges, CLI path browse/copy, error callout box (never fake 0%), and live quota ring previews.

---

## 2. Modified & Added Files

All edits strictly respect `docs/UI-CONTRACT.md`. Core, Infrastructure, `MonitorViewModel`, `PetEditorViewModel`, `PetAssets`, `AnimationPreview`, `PetSprite`, `PlatformWindow`, `Program`, packaging scripts, and GitHub workflows were **not modified**.

| File | Change |
|---|---|
| `src/DesktopPet.App/UiTheme.cs` | **Added** — Dark/Light `UiPalette`, global Avalonia Fluent styles & `ThemeDictionaries`, cached metric brush resolver, countdown formatter, badge & checkerboard helpers. |
| `src/DesktopPet.App/Application.cs` | **Modified** — Registered `UiTheme.Register(this)` in `Initialize()` only. |
| `src/DesktopPet.App/QuotaGaugeView.cs` | **Modified** — Upgraded 1/3 + 2/3 segmented ring & 360° full ring rendering, per-segment tracks, divider cuts, dashed empty state, smooth event-driven animation, multi-group cards, and structured legend rows. |
| `src/DesktopPet.App/DashboardWindow.cs` | **Modified** — Redesigned hover dashboard header with vector icon toolbar, compact metric cards, theme-aware styling, and zero-recreate value updates. |
| `src/DesktopPet.App/PetWindow.cs` | **Modified** — Styled in-app notification toast and delegated `MetricBrush` to cached `UiTheme.ResolveMetricBrush` (no load, animation, state, or hover policy changes). |
| `src/DesktopPet.App/SettingsWindow.Shell.cs` | **Modified** — Redesigned header, quick theme/language pills, pill navigation bar, fixed status/save footer, `ToggleSwitch` rows, `EqualRow`, and selectable copy-path box. |
| `src/DesktopPet.App/SettingsWindow.cs` | **Modified** — Reorganized General, Rules, and About pages into compact responsive cards with semantic save/startup feedback. |
| `src/DesktopPet.App/SettingsWindow.Pets.cs` | **Modified** — Upgraded character library cards, checkerboard animation stage, one-click action pills, monochrome transport controls, issues banner, and action management layout. |
| `src/DesktopPet.App/SettingsWindow.Monitor.cs` | **Modified** — Upgraded Widgets 3-column editor with in-place live preview updates, color swatches, AI ring visual options, presets card, and redesigned AI settings cards. |
| `tests/DesktopPet.Tests/UiTests.cs` | **Added** — Unit tests for countdown formatting, theme-aware metric brushes, quota provider status resolution, bilingual status labels, and status palette mapping. |
| `docs/UI-DELIVERY.md` | **Updated** — This Antigravity UI delivery report. |

---

## 3. Verification Results

### Automated Build & Tests

| Check | Result | Details |
|---|---|---|
| `dotnet build DesktopPetMonitor.sln` | **Pass** | 0 warnings, 0 errors |
| `dotnet test DesktopPetMonitor.sln --no-build` | **Pass** | 47 / 47 passed (43 existing + 4 new UI tests) |
| `dotnet build DesktopPetMonitor.sln -c Release` | **Pass** | 0 warnings, 0 errors |
| `dotnet test DesktopPetMonitor.sln -c Release --no-build` | **Pass** | 47 / 47 passed |
| `DesktopPet.App.exe --smoke-ui` (isolated `DESKTOPPET_DATA_DIR`) | **Pass** | Exit code `0` |

### Windows GUI Visual Verification & Screenshots

All screenshots were captured in an isolated `DESKTOPPET_DATA_DIR` using Per-Monitor DPI v2 (`150%` scaling) window-only capture (`PrintWindow`), containing zero desktop/user-private content or local usernames. Temporary test stubs were deleted after capture; formal app code uses real providers exclusively.

Screenshots stored in `artifacts/ui-screenshots/` (gitignored per `.gitignore`):

| Screenshot | Verified Scope | Result |
|---|---|---|
| `artifacts/ui-screenshots/pet-window.png` | Transparent pet window (`180×180` logical / `270×270` physical) | **Pass** |
| `artifacts/ui-screenshots/dashboard-dark-rings.png` | Dark 320px hover dashboard: vector toolbar, pinned state, CPU/Memory cards, Codex 1/3 (60% = 72°) + 2/3 (40% = 96°) segmented ring, Antigravity ring, countdowns | **Pass** |
| `artifacts/ui-screenshots/dashboard-dark-antigravity-groups.png` | Antigravity multi-group separation: `Gemini Models` (1/3 + 2/3 segmented ring) + `Claude & GPT` (Weekly-only 360° full ring, no blank 1/3) + Time card | **Pass** |
| `artifacts/ui-screenshots/dashboard-light-compact.png` | Light 280px compact dashboard + failed CLI (`Unavailable` badge, dashed empty ring, `—`, no fake `0%`) | **Pass** |
| `artifacts/ui-screenshots/settings-dark-general.png` | Settings `1120×820` Dark bilingual General page (2-column cards, toggles, numeric alignment, fixed Save bar) | **Pass** |
| `artifacts/ui-screenshots/settings-dark-pets.png` | PNG Animation Studio: character card thumbnail + active/built-in badges, checkerboard stage, 8 action pills, monochrome playback bar, frame counter, properties | **Pass** |
| `artifacts/ui-screenshots/settings-dark-widgets.png` | Widgets 3-column editor: metric list, simulated hover panel preview with live CPU/Memory/Codex ring, color swatches, aligned buttons | **Pass** |
| `artifacts/ui-screenshots/settings-dark-ai.png` | AI Settings: polling bar, Codex & Antigravity cards, Connected badges, CLI path controls, live rings | **Pass** |
| `artifacts/ui-screenshots/settings-dark-rules.png` | Rules page: notification/quiet-hours card + rule cards with `→ Working` / `→ Warning` badges | **Pass** |
| `artifacts/ui-screenshots/settings-light-en.png` | Light theme + English-only UI (`1120×820`) | **Pass** |
| `artifacts/ui-screenshots/settings-light-widgets.png` | Light theme Widgets editor + unconfigured dashed Antigravity ring (`Not configured`) | **Pass** |
| `artifacts/ui-screenshots/settings-small-640x500.png` | Small window `640×500`: responsive wrap, zero overflow, zero overlapping controls | **Pass** |

### Items Marked `NotRun`

- **macOS manual GUI verification** (Spaces, fullscreen, menu bar, click-through): `NotRun` (Windows priority per task spec).
- **Physical multi-monitor drag & OS startup reboot test**: `NotRun` (code retains `Screens.ScreenFromPoint` and `RenderScaling` clamping; requires multi-monitor manual desktop session).
- **Live end-to-end real-account Codex/Antigravity CLI OAuth query**: `NotRun` in public screenshots to avoid capturing personal quota/credentials; isolated schema-accurate CLI stubs were used for ring visual verification, and `QuotaTests` covers official Codex/Antigravity JSON schemas.

---

## 4. Open Issues & Core/Codex Interface Requests

No blocking UI defects remain. Optional Core enhancements for Codex if desired in a future iteration:

1. **Explicit 3-way Panel Placement Enum (Optional)**: Currently `AppSettings` exposes `bool PanelLeft` (which prefers Left or Right and automatically flips at screen edges in `DashboardWindow.Reposition`). If an explicit 3-option setting (`Auto` / `Left` / `Right` — e.g., `Auto` choosing side based on monitor half) is desired, Codex can add a `PanelPlacement` enum property to `DesktopPet.Core.AppSettings` and normalize it in `SettingsStore`.
2. **Real-time Hover Delay / Active Pet Name Binding**: Currently `DashboardWindow` displays a fixed `"DesktopPet"` header label. If Codex exposes the active pet's display name on `MonitorViewModel`, `DashboardWindow` can display it directly in the header without reading manifest files from UI.
3. **Rule Creation / Deletion**: `SettingsWindow.Rules` currently edits the persisted `Settings.Rules` list. Adding/removing custom rules in UI would benefit from a small helper or default rule factory in Core if desired.

---

## 5. Codex Integration Instructions

1. Inspect this branch (`antigravity/hover-dashboard-ui`) diff against baseline `5c512a6`:
   ```powershell
   git diff 5c512a6..HEAD --stat
   ```
2. Verify zero unintended changes outside UI & UI tests (`Core`, `Infrastructure`, ViewModels, animation engine, providers, workflows untouched).
3. Run full build and tests after merging/cherry-picking into the integration branch:
   ```powershell
   dotnet build DesktopPetMonitor.sln -c Release
   dotnet test DesktopPetMonitor.sln -c Release --no-build
   ```
4. Optionally review screenshots in `artifacts/ui-screenshots/` (or re-capture with real local pet/CLI data in an isolated `DESKTOPPET_DATA_DIR`) before packaging a release.

## 6. Independent integration acceptance

Codex inspected the 11 changed files and cherry-picked `6ba37fe` as `187e19e`. The Settings conflict retained the Codex rule editor and the Antigravity layout. The integrated build retains all four UI tests. Follow-up review fixed visibility-aware ring timers, cache bounds and reuse when the quota window changes. Windows passed 50 automated tests and the native dashboard smoke after the small-display following test was corrected.

The integrated app exercised all six settings pages, both themes and languages, two window sizes at 150% DPI, widget preset persistence, character switching and the legacy PNG pack locally. [Independent acceptance and screenshots](ACCEPTANCE.md).
