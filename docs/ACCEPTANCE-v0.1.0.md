# v0.1.0 验收记录

2026-12-11：按用户追加决策采用 **Windows 优先验收**。macOS 保留全部适配与自动构建；
macOS 人工桌面验收暂不要求，其专属行为明确标记「待验证」，不阻塞发布。

| 项目 | 结果 | 证据与范围 |
|---|---|---|
| .NET 10 / Avalonia / DI / MVVM | Pass | Release 构建，0 warnings / 0 errors |
| Windows 透明窗口与角色 | Pass | 实际窗口截图和 UI 操作；PNG 动画正常显示 |
| 静态 PNG 导入替换 | Pass | 原生文件夹选择器导入测试图，立即变为橙色角色；无重新编译 |
| 角色配置恢复 | Pass | 自包含程序重启后恢复导入角色 |
| 自定义面板 | Pass | UI 添加项、改名、排序与保存；重启显示 UI Test CPU |
| 核心自动测试 | Pass | 16 项；实际 Windows/macOS 采样、规则、配置、资源路径、Provider 解析与缺测 |
| Codex 官方额度 | Pass | codex-cli 0.174.0-alpha.17，account/rateLimits/read 返回真实额度及 reset |
| Antigravity 官方额度 | Pass | agy 1.5.29，usage --json；两模型组四个额度窗口；num_turns=0 |
| GPU / 温度 | Unsupported | 明确显示不支持，无虚构值 |
| 外部 AI 任务生命周期 | Unsupported | 没有可靠事件订阅，不模拟 Started / Completed |
| Windows 自包含包 | Pass | 包内程序实际运行；--self-test 和 --smoke-ui |
| macOS ARM64 自动化 | Pass | GitHub macos-26 Runner 原生 build/test/package/self-test；GUI startup smoke 通过 |
| macOS Spaces / 全屏 / 菜单栏 / 穿透 | 待验证 | 按最新用户决策不要求人工验收、不阻塞 Windows 发布 |
| 签名与公证 | Not configured | 不声称 Windows 签名或 Apple 公证 |

## 实际性能短测

Windows 20 个逻辑处理器，静态导入角色、4 个监控项、系统采样 1 秒。
20.017 秒内进程累计 CPU 时间 0.71875 秒，工作集 195.5 MiB。
约为单核 3.59%，整机 CPU 容量 0.18%。这不是长时间驻留、动画压力或内存泄漏验收。

## 代码审查与修复

- 单帧非循环 Idle 动画不再递归切换，避免栈溢出。
- PNG 解码移出 UI 线程；角色切换采用版本号防止旧加载覆盖新选择。
- 图片尺寸限 4096；角色包最多 512 帧、单文件 8 MB、总资源 256 MB；路径越界和链接资源拒绝。
- 资源缺失回退、共享帧复用、释放去重；旧版本异步加载完成后立即释放。
- Widget ID 去重，刷新间隔真正控制渲染缓存；配置原子替换，损坏 JSON 留存。
- CLI 使用参数列表，无 shell 拼接；超时/取消终止子进程，错误不覆盖成虚构额度。
- Token 用量不作为额度；零额度保留，缺测返回 Unavailable。
- 规则持续时间、优先级、重复提醒、安静时段均有独立测试。
- NuGet 漏洞扫描未报告已知漏洞；包内携带第三方 license/notice/nuspec。

## 已知限制

GIF/WebP 动画暂未解码，使用 PNG 序列；UI 使用中英双语标签。
通知使用本应用浮层，未集成操作系统通知中心。AI 生命周期目前不跨进程订阅。
开机启动配置已实现，但未在本机实际注销/重启测试。
硬件监控、通知和窗口行为仍应持续做长期运行及多显示器实测。
