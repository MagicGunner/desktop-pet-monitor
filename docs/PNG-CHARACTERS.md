# PNG characters / PNG 序列帧角色

Generate transparent PNG frames in Gemini, export them into folders, then import directly. No source changes or recompilation are needed. A single PNG is a valid static character. GIF/WebP are not sequence formats in this release.

```text
my-pet/
  pet.json                 optional when importing
  idle/1.png
  idle/2.png
  idle/10.png
  walk/1.png
  thinking/1.png
  working/1.png
  sleep/1.png
  happy/1.png
  warning/1.png
  interaction/1.png
```

An action folder or multiple PNG files can also create a character. A ZIP may contain this folder or its contents. ZIPs must describe one character. Natural sorting orders 1, 2, 10. Explicit `frames` lists preserve your chosen order.

## Version 2 configuration

```json
{
  "schemaVersion": 2,
  "id": "my-pet",
  "name": "My pet",
  "resourceVersion": "1.0",
  "defaultState": "Idle",
  "fallbackState": "Idle",
  "defaultFps": 12,
  "defaultScale": 1,
  "width": 512,
  "height": 512,
  "offsetX": 0,
  "offsetY": 0,
  "actions": {
    "Idle": { "frameDirectory": "idle", "fps": 12, "loop": true, "speed": 1, "scale": 1, "offsetX": 0, "offsetY": 0, "priority": 0 },
    "Walk": { "frameDirectory": "walk", "fps": 15, "loop": true, "priority": 20 },
    "Interaction": { "frames": ["interaction/1.png"], "fps": 8, "loop": false, "priority": 60 }
  }
}
```

512×512 is a useful starting canvas, not a requirement. PNG alpha bytes are copied unchanged. Each frame's dimensions are inspected; mixed sizes produce a warning and render centered with the aspect ratio preserved. The desktop display fits large canvases into a reasonable initial window; user scale and action scale remain configurable.

Existing version 1 / unversioned manifests remain readable. Missing FPS uses `defaultFps`; absent priorities use the standard state priorities. Unknown future schema versions are rejected explicitly. State names are case-insensitive; custom action names are supported. An unavailable requested action falls back to configured fallback, then Idle, then the first usable action.

The v0.3.0 importer also reads legacy `states` manifests with a numeric `frames` count. It reads
`canvasSize` as a scalar, a width/height pair or an object, recognises `bottom_center` and
normalized anchors, and finds matching action directories case-insensitively. The count is checked
against the actual PNG files before copying. The importer saves schema 2 including the normalized
anchor and playback settings in the new library entry. The original folder or ZIP is read-only
during import. A frame-count mismatch names the affected action and reports both counts.

## Playback and editing

- FPS 1–60; speed .1–4; action/default scale .1–4; offsets ±2048; priority 0–1000.
- Loop repeats; non-looping sustained actions hold the final frame. Transient Interaction/Happy returns to the prior sustained state after one cycle. A higher-priority sustained state can interrupt a transient action.
- Default priorities: Warning 100, Happy 70, Interaction 60, Working 40, Thinking 30, Walk 20, Sleep 5, Idle 0. Edit priorities per character/action.
- Actual movement triggers Walk; lack of interaction with the pet triggers Sleep after the configured interval. Click triggers Interaction. Existing monitor rules can select AI-related states. External AI task start/finish events are not fabricated; providers currently supply quota, not task lifecycle events.
- Preview supports play/pause/restart, action selection and paused single-frame inspection. Reordering and replacing frames is persisted. Selecting a character for preview does not activate it until Use/Activate is chosen.
- In v0.3.0, the pet and open preview share immutable bitmap leases. The current action is decoded
  on demand, with at most one small unused action retained per loaded character. Changing actions
  keeps the previous visible frame until the next one is ready.
- Imported characters are independent copies with unique IDs. Reimporting creates another character; it never overwrites an existing one. Bundled demo resources are read-only; import a copy to edit them.

## Storage and failure handling

User resources live under OS ApplicationData/DesktopPetMonitor/pets, separate from application updates. The original import folder/ZIP can be removed after successful import. Settings persist the active character. Resource changes use unique frame directories and atomic manifest replacement, so failed replacement retains the previous usable manifest. Old frame directories are retained until the character is deleted to avoid invalidating concurrent readers.

Corrupt/missing PNG frames are reported and skipped; valid frames remain usable. If no usable frames remain, import/save fails with a clear error. Removing the last usable action is rejected. A missing active character falls back to bundled Orbit when the application starts.

Limits: 512 frame references, 64 actions, 8 MB per PNG, 4096×4096 decoded dimensions, 256 MB per character. ZIP entry counts and expanded sizes are bounded. Absolute paths, directory traversal and linked resources are rejected. These limits protect interactive playback and apply equally to all import paths.
