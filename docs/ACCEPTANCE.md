# DesktopPet Monitor v0.4.0 验收记录

2026-12-12 · Windows 优先。保留 [v0.3.0 记录](ACCEPTANCE-v0.3.0.md)。

## 构建与隔离

- 主分支基点 37e1560。开发分支 codex/email-reminders，见 [PR #3](https://github.com/MagicGunner/desktop-pet-monitor/pull/3)。
- Windows 本地 .NET 10.0.116，Release 构建 0 警告、0 错误，72 项自动化测试通过、0 跳过。包含原有 50 项桌宠、PNG、监控、AI 圆环和 UI 测试。
- [7bcd62d 原生 CI](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48925703267) 通过。Windows x64 和 macOS ARM64 分别执行测试、独立发布、自检和 GUI 悬停面板冒烟。Mac 运行器为 macos-26。
- Windows 本地原生场景可用 `dotnet run --file scripts/AssistantSmoke.cs -c Release -- artifacts/v04-ui` 重放。测试建立独立临时资料目录，应用内邮箱来源是本地测试提供程序。未配置或读取任何真实账号、OAuth 客户端、私人图片或用户设置。
- `dotnet list DesktopPetMonitor.sln package --vulnerable --include-transitive` 在验收时未报告已知漏洞。

## 架构与功能

| 范围 | 验收内容 |
| --- | --- |
| Core | 纯时间计算、消息及账号契约、隐私与过滤规则、优先队列。一次、每天、每周、月末跳过或最后一天、连续间隔和限定时段，测试了开始结束边界、夏令时、错过补偿与防重复。 |
| Infrastructure | 提醒独立异步等待，写入或时间变化后重算等待。原子快照、备份回退、重启、独立延后、完成和跳过。多账号互斥、故障隔离、游标和去重恢复。 |
| Gmail | 模拟 HTTP 验证首次基线、分页、重复 ID、删除竞态、History 失效、令牌轮换与 401 后刷新。 |
| Microsoft Graph | 模拟 Inbox delta、不可变 ID、括号式 continuation、过期链接、拒绝外域、限流和最小权限授权请求。 |
| IMAP | 临时 TLS 回环服务验证真实 MailKit 会话、EXAMINE、UID 搜索、信封读取、未读计数，不取正文。另测 UIDVALIDITY 变化和未配置状态。 |
| App | AssistantViewModel 与 MonitorViewModel 对接。九个设置页和两个编辑器在 150% DPI、1080×800 深色双语、640×510 浅色英文下运行并截图。托盘隐藏后仍按时弹窗。原生按钮事件 +10 min 生成独立延后，恢复显示后打开通知中心。修复再次 Show 重启服务的问题。 |
| 联动 | 邮件、提醒、手动优先级与 Interaction 回退，通知过滤、隐藏主题、本地处理、Widget 总数和分账号未读、待处理、下次时间。Windows 当前用户 DPAPI 读写、服务器隔离、移除。 |

[测试邮箱](screenshots/v0.4/Email-dark.png) · [邮件气泡](screenshots/v0.4/mail-bubble.png) · [提醒](screenshots/v0.4/reminder-bubble.png) · [通知中心](screenshots/v0.4/Notifications-dark.png) · [限定时段编辑器](screenshots/v0.4/Reminders-dark-editor.png) · [小窗口](screenshots/v0.4/Reminders-light.png)

## 性能

取样版本 c2061b8 加 0.4.0 版本字段。Windows x64 自包含，默认 Orbit，面板隐藏、设置关闭，AI 和真实邮箱关闭，每分钟一个无声后台提醒。进程约 5 秒一次，611.63 秒共 122 个样本。GC 日志从打开窗口后开始，最后一个样本在 601.39 秒。未主动触发 GC。

| 观测 | 结果 |
| --- | --- |
| Working Set | 中位 191.9 MiB，末次 245.6 MiB |
| Private Bytes | 中位 132.5 MiB，末次 173.4 MiB |
| CPU | 进程用时 24.09 秒，按 20 逻辑核归一化为整机 0.197% |
| 实际帧率 | 均值 7.98 FPS，目标 8 FPS |
| GC | Gen 0 / 1 / 2 分别 9 / 3 / 1，累计分配 123.4 MiB，末次托管内存 27.1 MiB |
| 调度落后 | 10 次全部触发，均值 6.73 ms，中位 6.29 ms，最大 12.76 ms。从计划时间到生成通知记录，不含 UI 排队。 |
| 邮件与隐藏 | 独立 Windows 原生验收中，模拟邮件同步 68 ms（含 60 ms 人为延迟），隐藏桌宠时到期记录落后 8.2 ms。 |

约第 9 分钟出现一次内存阶跃，后续短时间维持在较高水平。运行期间无进程异常、漏发或重复。该时间窗不足以判定长期内存趋势。模拟耗时不能用于推断外部服务时延。

## NotRun 与边界

真实 Gmail、Microsoft 和外部 IMAP 账号授权及打开邮件、系统休眠唤醒和登录重启、长时间联网负载、macOS 实机 Keychain、菜单栏、声音和桌面行为均未验证。Windows 原生场景使用应用内事件和视觉树截图，未对每个控件逐个物理点击。两个包均未签名，macOS 未公证。

参阅[邮件和 OAuth](EMAIL.md)、[提醒](REMINDERS.md)、[数据说明](PRIVACY.md)。

## 正式发布核验

2026-12-12 香港时间 11:41 发布 [v0.4.0](https://github.com/MagicGunner/desktop-pet-monitor/releases/tag/v0.4.0)。标签对应合并提交 `a673e5268b6f0e780d6551e7ffc29ca9c06ef7f5`，与通过验收的 `37ac220` 文件树一致。正式版包含两份 ZIP 和两个 SHA-256 文件，未标记为草稿或预发布。

- [最终 PR 检查](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48926152788) 和 [主分支 CI](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48926355336) 均通过。Windows 原生场景复测同步 69 ms，隐藏时调度延迟 7.8 ms。
- [发布工作流](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48926381791) 在两个原生平台重新构建、运行测试和自检。草稿附件经下载、逐字节比对、解压完整性与 SHA-256 检查后才正式发布。
- [发布后复测](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48926608326) 在 Windows 重新下载公开附件并核验两个包的哈希，解压 Windows 包后执行 `--self-test` 和 `--smoke-ui`，全部通过。
- 本机使用不带凭据的公开链接下载两个 ZIP 和校验文件。SHA-256 与 GitHub 一致，Windows 441 条、macOS 511 条，文件名审查未检出私人角色、账号配置或密钥文件。解压的 Windows EXE 产品版本含完整标签提交，在单独的测试数据目录中两项自检均退出 0。

| 官方包 | 字节数 | SHA-256 |
| --- | ---: | --- |
| [Windows x64](https://github.com/MagicGunner/desktop-pet-monitor/releases/download/v0.4.0/DesktopPetMonitor-v0.4.0-win-x64.zip) | 78,189,387 | `7c7b237c13a8a3b2d689561a2ad8433bc90f26b0dff877f315da82b6a4f47986` |
| [macOS ARM64](https://github.com/MagicGunner/desktop-pet-monitor/releases/download/v0.4.0/DesktopPetMonitor-v0.4.0-macos-arm64.zip) | 47,516,401 | `d2dbebe46d37fb281df387cf030747b401307b8e24ee2941cc38c712f19ab27b` |
