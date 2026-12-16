# DesktopPet Monitor

A configurable .NET 10 / Avalonia desktop companion for Windows and macOS.
透明桌宠、本机性能监控、可配置面板与可扩展 AI 额度 Provider。

DesktopPet Monitor runs from the system tray. Hover over the pet to see the last AI quota sample,
then click the circular arrow to refresh. Right-click the pet or click its tray icon to open Settings.
The tray keeps both services running when the pet or hover dashboard is hidden.

### 任务栏与网速 / Taskbar & live speed

Windows 下打开 **设置 → 任务栏**，开启停靠，选择显示器和位置。可选靠左、居中、靠右或自定义百分比。竖向任务栏对应顶部、中间和底部。桌宠覆盖在任务栏上，请选择空白处。显示器断开时回到桌宠所在屏幕，任务栏不可见时停在工作区底部。循环动作在 **通用 → 任务栏停靠** 设置。托盘可切回桌面，恢复原位并重新启用闲置贴边。

勾选 CPU、内存、下载、上传、Codex 和 Antigravity，用箭头排序，选中名称后调整字号、色板或 #RRGGBB 色值。点击 **保存全部** 应用。升级时保留旧版网速显示选择，点击 **恢复默认组件** 可一次开启六项。悬停面板的网速开关仍在 **通用 → 网速显示** 和 **流量**，与任务栏独立。

**左键单击任务栏宠物或迷你圆环** 会立即重新采样流量并刷新启用的 AI 服务。单击网速查看应用流量，右键打开设置。启动、悬停和预览不查询 AI。圆环显示剩余额度，每个模型组单独显示。上方 120° 表示 5 小时，下方 240° 表示每周，单一窗口使用整圈。两段可分别调色。悬停查看组名和重置倒计时。无有效数据时显示灰环和横线。

**流量 → 网络测速与 IP** 可查看、复制本机 IPv4 和 IPv6。点击「查询公网 IP」查看出口地址。点击「开始测速」测量到 [Cloudflare](https://github.com/cloudflare/speedtest) 的 HTTP 延迟、下载和上传速度。单次约消耗 10 MiB，可取消。测速结果使用 Mbps，可能受代理、VPN 和网络拥塞影响，仅反映到该节点的短时吞吐量。

On Windows, **Settings → Taskbar** controls monitor, position, item order, size and colors separately from the dashboard. Choose the looping animation in General. Left-click the taskbar pet or a ring to refresh traffic and enabled AI providers. Click a rate to open Traffic. Each ring shows remaining quota for one group. The pet floats over the taskbar without reserving space. Switch back from the tray.

### 本次流量 / Session traffic

启动桌宠后，悬停面板显示本次运行的累计下载和上传。点击 **查询流量**，或从托盘进入 **流量** 页，查看总量、筛选应用和按用量排序。应用列表是查询时的快照，点击 **查询应用流量** 可刷新。退出桌宠后清零。

Windows 权限不足时，列表先显示现有 TCP 连接数。点击 **授权采集应用用量** 并通过系统提示后，独立采集进程开始按应用统计 TCP 和 UDP 字节。想从下次启动时就统计，请勾选 **启动时请求应用流量权限** 并保存。授权前的应用用量无法补算。已有采集权限时自动开始。

**已匹配代理** 表示连接对端与显式代理的 IP 和端口相符。旁边的数字是匹配到的流量。**混合** 表示同一应用既有匹配也有未匹配的流量。未匹配不能证明直连，TUN、透明代理和自动配置可能无法识别。macOS 使用进程采样，短连接可能遗漏，代理显示未知。虚拟网卡和代理转发可能重复计数，请勿将合计作为计费依据。

Open **Traffic** from the dashboard or tray. Adapter totals reset on exit. On Windows, **Enable app metering** starts per-process byte counts after approval. Save **Request metering access at startup** to request access on subsequent launches. Otherwise a limited session shows active TCP connections. Proxy badges match explicit IP and port pairs. Unmatched traffic may still be proxied. macOS samples processes and reports proxy use as unknown.

### 内置角色 / Built-in pets

| | 越前龙马 · Ryoma | 苍崎青子 · 暮光 | Orbit |
|---|---|---|---|
| 常态 | <img width="155" src="assets/pets/ryoma-echizen/idle/001.png" alt="Ryoma"> | <img width="155" src="assets/pets/aozaki-aoko-edge/idle/001.png" alt="Aoko"> | <img width="110" src="assets/pets/orbit/Idle/000.png" alt="Orbit"> |
| 贴边 | <img width="110" src="assets/pets/ryoma-echizen/hidden/003.png" alt="Ryoma resting"> | <img width="110" src="assets/pets/aozaki-aoko-edge/hidden/003.png" alt="Aoko resting"> | 使用休眠动作 / Sleep |

全新安装默认使用越前龙马。打开 **设置 → 角色**，选择角色后点击 **启用并设为默认**。内置角色无需导入。点击 **创建可编辑副本** 即可单独调整帧和速度。

New installations start with Ryoma. Switch characters under **Settings → Pets → Use as default**. Existing selections are preserved. Use **Create editable copy** to customize animations independently. See [artwork notes](docs/DISTRIBUTION.md).

### 闲置贴边 / Idle docking

在 **通用 → 闲置贴边** 选择任一边缘或四个角点。角点自动对齐工作区，不受沿边百分比影响。Choose any edge or corner of the current workspace. Corners ignore the edge position slider.

常态桌宠的基准尺寸缩小了 25%。在 **通用 → 闲置贴边** 可调整开关、时间、边缘、沿边位置和收起后的比例。默认闲置 180 秒后，桌宠缩到常态的一半，停在当前显示器底边 85% 处。休眠和贴边分别计时，想先播放睡眠动作可将休眠时间设得更短。点击或悬停 350 毫秒回到原位。托盘菜单的「立即贴边」可直接预览，「隐藏」仍会完全隐藏。

Add a looping action named `Hidden` in Pets or declare it in `pet.json`. Use a square transparent PNG with the resting surface along the bottom. The app rotates this pose to match the selected edge. Pets without it stay upright and use Sleep, then Idle. Repeat file references in the action’s `frames` array to hold a pose without duplicating PNG files. Docking never triggers quota queries.

- [邮箱和 OAuth 设置 / Email setup](docs/EMAIL.md) covers Gmail, Outlook / Microsoft 365 and encrypted IMAP. Bring your own client registration or IMAP app password. No credentials are bundled.
- [自定义提醒 / Reminders](docs/REMINDERS.md) covers one-time, daily, weekly, monthly, interval and working-hours schedules. Export and restore from the Reminders tab.
- Open **Notifications** to handle a reminder, snooze for 5–30 minutes, or open an email. Configure unread counts, next reminder and pending reminders under **Widgets**.
- [数据与隐私 / Privacy](docs/PRIVACY.md) and [验收报告 / Acceptance](docs/ACCEPTANCE.md).

The native screenshots below use a local fixture. Real mailbox authorization is unverified.

![Quota gauges after clicking Refresh](docs/screenshots/v0.4.2/hover.png)

![Email bubble with example.test fixture](docs/screenshots/v0.4/mail-bubble.png)
![Reminder with snooze controls](docs/screenshots/v0.4/reminder-bubble.png)
![Notification center](docs/screenshots/v0.4/Notifications-dark.png)

![Hover dashboard with demo quotas](docs/screenshots/v0.3/final/dashboard-segments-dark.png)
![PNG animation studio](docs/screenshots/v0.3/final/settings-pets-dark.png)
![Widget editor](docs/screenshots/v0.3/final/settings-widgets-dark.png)

## Downloads / 下载

[CI builds](https://github.com/MagicGunner/desktop-pet-monitor/actions/workflows/build.yml)
provide Windows x64 ZIP and macOS ARM64 `.app` ZIP after native tests pass.
[Releases](https://github.com/MagicGunner/desktop-pet-monitor/releases) host downloadable versions.
CI artifacts require GitHub login.

Windows: extract the entire ZIP into a writable folder and run `DesktopPet.App.exe`.
macOS: extract and move `DesktopPetMonitor.app` to Applications. Builds are unsigned
and not notarized. Follow your organization's Gatekeeper policy; do not disable
system security. On managed devices, approval from the administrator may be needed.

## Usage / 使用

- Drag the pet to move; right-click the pet or choose Settings from the tray/menu bar.
- Hover over the pet to open the dashboard. Move into the dashboard to keep it open,
  or pin it. Settings → General changes the hiding delay, width and side.
- AI usage is manual only. Click the taskbar pet, a mini ring, the dashboard refresh icon or Settings → AI → Refresh.
  Opening the app, hovering, pinning and waiting in the background never query a quota provider.
  Each card shows its last sample time. Reset countdowns advance locally. Older polling preferences
  are ignored. Email sync, reminders and system metrics keep their own schedules.
- Windows hides the standard taskbar buttons for the pet, dashboard and settings. Use the notification area
  icon to reopen Settings, show or hide the pet, or exit. Check the overflow menu if needed.
- Settings → Pets accepts character folders, ZIP packs, action folders and multiple PNG files.
  Preview immediately, edit FPS/loop/speed/scale/offset, reorder frames, replace/add/delete actions,
  then activate the character. Imported resources are independent copies. No recompilation is needed.
- Settings → Widgets: add/remove, select a metric and visualization, rename, set color,
  font, width, format and refresh interval. Drag a row or use ↑/↓ to reorder.
- Save all persists the layout. Save/load named presets; disable Show panel for pet-only mode.
- Settings → AI: enable Codex, supply the path to the official `codex` executable,
  sign in using the CLI separately, then Refresh now. Windows Store users may need
  to locate the executable bundled with their Codex installation.
- The `codex.quota` and `antigravity.quota` widgets show a ring for each model group.
  The 5-hour track spans 120° at the top and Weekly spans 240° at the bottom.
  Both fills expand symmetrically. A single valid window uses 360°.
  Duplicate quota rows share a gauge in the preview and dashboard. They remain editable
  in Widgets and the legacy metric IDs remain available for rules.
- Antigravity: install the official `agy` CLI 1.5.22+, sign in separately, enable the
  provider and set the executable path. Windows default `LocalAppData/agy/bin/agy.exe`
  is detected when available. `agy usage --json` supplies Gemini and other-model
  weekly/five-hour buckets, available separately in the widget selector.
- Quiet hours suppress reminders. A sustained rule notifies only once until the condition clears.
- The tray Show action disables click-through so input can be recovered.

## Character packs / 角色包

```json
{
  "name": "My pet",
  "width": 180,
  "height": 180,
  "offsetX": 0,
  "offsetY": 0,
  "actions": {
    "Idle": { "fps": 8, "loop": true, "frames": ["idle/000.png", "idle/001.png"] },
    "Happy": { "fps": 12, "loop": false, "frames": ["happy/000.png"] }
  }
}
```

Supported states include Idle, Walk, Sleep, Thinking, Working, Happy, Warning, Interaction and the optional Hidden pose for docking.
Missing actions use the configured fallback, then Idle, then the first available action. Invalid/missing characters
fall back to the bundled Orbit. Action names are case-insensitive.
Without `pet.json`, PNGs in the root or state-named subfolders are recognized automatically.
Filenames use natural ordering (1, 2, 10); explicit frame lists preserve custom ordering. Up to 512 frames, 8 MB per frame;
frames are decoded at a bounded width. GIF/WebP animation is not implemented yet.
Import copies resources into the user's own library. Never publish private imported images.

See [PNG character guide](docs/PNG-CHARACTERS.md) for versioned `pet.json`, ZIP imports,
per-action settings, damaged-frame handling, state priorities and storage behavior.

## Build / 开发

Install .NET SDK 10, then:

```sh
dotnet build -c Release
dotnet test -c Release
dotnet run --project src/DesktopPet.App
```

For repeatable visual checks, start with `--settings --settings-size=640x500` or
`--settings --settings-size=1120x820`. Use `DESKTOPPET_DATA_DIR` for an isolated test library.

On the target OS, run `pwsh scripts/package.ps1 -Rid win-x64` or `-Rid osx-arm64`.
The packages are self-contained and do not require users to install .NET.

Architecture: Core holds serializable settings, widgets, rules and Provider contracts.
Infrastructure implements JSON persistence, resource imports, native system sampling,
startup integration and read-only Codex stdio RPC. App holds Avalonia views and the
CommunityToolkit observable ViewModel, composed with Microsoft.Extensions.Hosting/DI.
Platform calls are isolated in SystemMetrics, StartupService and PlatformWindow.

Configuration is stored under OS ApplicationData/DesktopPetMonitor, including `pets/`.
Settings are written using temporary-file replacement. Corrupt JSON is retained as
`settings.json.invalid`. Diagnostic logs rotate at 1 MB and exclude CLI responses/secrets.

## Boundaries

- GPU and temperature: unsupported until a reliable platform-specific source is implemented.
- Antigravity: official `agy usage --json` verified with CLI 1.5.29. Missing CLI,
  login or incompatible output produces Unavailable, never guessed quota.
- External AI task lifecycle is not observed; no fabricated task-completed events.
- macOS GUI-specific Spaces, fullscreen, menu-bar and click-through remain pending
  verification and do not block this Windows-priority release.
- Settings support English or bilingual Chinese/English. Provider/system diagnostics may remain bilingual.
- Reminder delivery is currently in-app; native OS notification integration is pending.

Protocol references: [Codex App Server](https://developers.openai.com/codex/app-server),
[Antigravity usage](https://antigravity.google/docs/cli/commands/usage/).
License: [MIT](LICENSE). Original demo artwork is also MIT; see [distribution review](docs/DISTRIBUTION.md).
