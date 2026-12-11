# DesktopPet Monitor v0.3.0 正式验收

2026-12-12。Windows 为主要验收平台。测试使用隔离的 `DESKTOPPET_DATA_DIR`。正式包以 GitHub Actions 在原生平台生成的附件为准。

## 独立代码审查与集成

Antigravity 源提交为 `6ba37fe5806a5aaceb874b6e02aec028ab248c16`，基点为 `5c512a6`。审查了该提交的 11 个文件，涉及应用 UI、交付说明和四项 UI 测试。Core、Infrastructure、Provider、共享 PNG 解码器及 ViewModel 的实现不在该提交改动内。工作树保持独立。

通过 cherry-pick 集成至 `187e19ee590ecf55fce6d552a526c0c180c95bd1`。解决 `SettingsWindow.cs` 冲突时保留新版界面和核心分支已有的规则新增、移除、数据源、阈值方向和桌宠状态配置。保留独立窗口所有者、定位和跟随逻辑。四项交付 UI 测试完整保留。

审查后修正了圆环动画的有效可见性、单调时钟与跨额度窗口的插值边界。给颜色缓存增加边界，删除 Widget 时清理其预览缓存。确认设置切页和退出解绑 ViewModel 事件，停止预览计时，释放缩略图和帧租约。正常监控采样使用已有预览控件更新数据。

首轮 Windows CI 的 50 项测试通过，GUI smoke 退出失败。提交 `9b30a5e` 让跟随检查在小工作区沿水平方向触发可观测位移，并输出失败日志，保留原生跟随断言。复跑 Windows 测试、自检、独立面板启动与打包通过。规则摘要与键盘可达性修复分别为 `56f6359` 和 `0d1d878`，已通过真实设置窗口复测。

## Windows 独立验收

| 项目 | 结果 | 实际范围 |
| --- | --- | --- |
| Release 构建与测试 | Pass | `dotnet build DesktopPetMonitor.sln -c Release` 零警告、零错误；`dotnet test DesktopPetMonitor.sln -c Release --no-build` 50/50，包含四项交付 UI 测试 |
| 桌宠与悬停窗口 | Pass | 多次运行原生窗口 smoke，确认启动只显示桌宠、进入时弹出、跨入面板保持、固定、延迟关闭、跟随位置和桌宠尺寸不变。150% DPI 与屏幕边界计算通过 |
| 物理指针与多显示器专项 | NotRun | 最终 Windows 桌面自动化无法激活透明窗口。实际窗口通过应用内事件路径覆盖悬停状态，负坐标显示器、缩放和边界由定位测试覆盖 |
| AI 圆环 | Pass | 5h 120°、Weekly 240°；60% / 40% 的填充分别为 72° / 96°。单有效窗口 360°，两组 Antigravity 各自显示，灰色空环与不可用徽标，真实 0% 分开。复测倒计时、真实视图数据更新触发动画、切页停止 |
| 官方额度查询 | Pass | 集成候选实际查询成功。Codex 当前返回单 Weekly，Antigravity 返回两组各含 5h 和 Weekly。公开截图使用演示额度和路径占位符 |
| PNG 工作室 | Pass | 多 PNG 创建角色，新增／替换／删除动作，FPS 17 保存，单帧暂停检查，调整帧序，选择和设为默认。资源编辑走共享 ViewModel |
| 私有角色兼容 | Pass | v2 文件夹和原始旧式 ZIP 各 8 动作、54 帧。验证导入结果、底部居中锚点、原始清单及 ZIP 哈希。v2 帧字节与导入副本一致 |
| Widgets | Pass | 通过实际设置窗验证增删、上下排序、显示隐藏、标签与圆环模式编辑、预设保存恢复及设置文件读回。实体鼠标拖排序 NotRun |
| 设置与资源释放 | Pass | General、Pets、Widgets、AI、Rules、About 全覆盖。浅色、深色、中文／英文，640×500 与 1120×820、150% DPI。10 次角色切换和重开／关闭预览 |
| OS 开机启动重启、托盘长期驻留 | NotRun | 保留已有平台实现 |
| macOS 专属桌面行为 | NotRun | 原生自动化构建与烟测单独记录，Spaces、全屏、菜单栏、穿透待实机验证 |

截图仅含应用视觉树。公开 PNG 资源使用自绘 Orbit，私有图片、目录、额度、账号和配置不在公开附件中。

- [深色圆环](screenshots/v0.3/final/dashboard-segments-dark.png) · [浅色圆环](screenshots/v0.3/final/dashboard-segments-light.png) · [不可用状态](screenshots/v0.3/final/dashboard-failed-light.png)
- [双语设置](screenshots/v0.3/final/settings-general-bilingual.png) · [小窗口](screenshots/v0.3/final/settings-small-light.png)
- [PNG 工作室](screenshots/v0.3/final/settings-pets-dark.png) · [Widgets](screenshots/v0.3/final/settings-widgets-dark.png) · [AI](screenshots/v0.3/final/settings-ai-dark.png) · [规则](screenshots/v0.3/final/settings-rules-dark.png)

## 性能

v0.2.0 基线为默认常显面板。集成版测试使用默认隐藏面板、内置 Orbit、1 秒系统采样，并关闭账号额度查询。30 分钟性能样本来自已集成的 `187e19e`，持续 30 分 07 秒，361 个进程样本，无异常退出。之后的变更只涉及烟测、规则编辑摘要、角色选择键盘交互和文档，后台路径一致。本机实际 Windows 包校验值保存在相邻的 SHA-256 文件。

| 指标 | v0.2.0 基线 | v0.3.0 集成 |
| --- | ---: | ---: |
| Working Set 中位数 | 210.4 MiB | 142.3 MiB |
| Private Bytes 中位数 | 151.3 MiB | 98.2 MiB |
| 全机归一化进程 CPU 中位数 | 0.371% | 0.219% |
| Working Set 最后 3 分钟中位数 | 260.9 MiB | 186.2 MiB |
| Private Bytes 最后 3 分钟中位数 | 190.7 MiB | 132.2 MiB |
| 托管分配速率中位数（5 分钟计数器窗口） | 620.6 KiB/s | 169.4 KiB/s |
| 计数器窗口 GC（Gen 0 / 1 / 2） | 12 / 2 / 0 | 4 / 0 / 0 |
| Orbit 实际显示帧率 | 8.00 FPS（60 秒） | 8.00 FPS（去掉启动 2 分钟） |

进程中位数去掉启动前 2 分钟。此前任务管理器观测约 182.8 MB，表中采用统一采样方法测得的 v0.2.0 数据。集成版全程 GC 为 24 / 3 / 1，分配总量约 318 MB。后段进程内存出现一次阶跃，最后 3 分钟工作集在 185.8–186.5 MiB，补采窗口中最近一次 GC 后的堆大小为 2.27–2.32 MiB。未调用强制 GC。桌面活动和运行时版本可能影响对比，本次窗口内末段趋稳。

原始日志保留在本机忽略目录。前一阶段测量细节见 [核心候选记录](V0.3-DELIVERY.md)。

## 发布和已知边界

- [v0.3.0 正式 Release](https://github.com/MagicGunner/desktop-pet-monitor/releases/tag/v0.3.0) 对应 `06017fb412d19c2aa2cc33776cb528fc3412ea64`。[原生发布流水线](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48838709670) 和 [公开下载验证](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48839196867) 均通过。验证作业从 Release 重新下载两个 ZIP，校验 SHA-256，解压并运行下载得到的 Windows 程序自检和窗口 smoke。
- 完整分支与文件清单见 [PR #2](https://github.com/MagicGunner/desktop-pet-monitor/pull/2/files)，视觉改动见 [UI 交付记录](UI-DELIVERY.md)。
- 代码提交 `0d1d8783c418345d9a4b19da23b547cba6399636` 的 [Windows x64/macOS ARM64 原生 CI](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48837871747) 均通过构建、50 项测试、打包、自检和窗口 smoke。
- Windows x64 ZIP 和 macOS ARM64 应用 ZIP 未签名，macOS 未公证。
- GPU、温度和外部 AI 任务生命周期的支持边界与 v0.2.0 一致。macOS 原生桌面行为和实体多显示器拖动此次未验证。

| 正式下载 | SHA-256 |
| --- | --- |
| [Windows x64 ZIP](https://github.com/MagicGunner/desktop-pet-monitor/releases/download/v0.3.0/DesktopPetMonitor-v0.3.0-win-x64.zip) | `f3777553ba9e0b8912a3b03602a47dc90ef213e8463ef220629f25331fc53e0f` |
| [macOS ARM64 ZIP](https://github.com/MagicGunner/desktop-pet-monitor/releases/download/v0.3.0/DesktopPetMonitor-v0.3.0-macos-arm64.zip) | `6cb8c10c24ff69500020acf8864c733b402fc891b1541bf0924aa314b67573a1` |
