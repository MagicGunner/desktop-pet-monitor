# DesktopPet Monitor v0.4.1

2026-12-12 · [v0.4.0 验收归档](ACCEPTANCE-v0.4.0.md)

- Windows Release 构建通过，75 项自动化测试通过。5h 与 Weekly 分界对称分布在 10 点和 2 点。60% × 120° = 72°，40% × 240° = 96°。动画的中间帧保持同一对称轴，单一额度窗口保留 360°。
- 用隔离目录、本地模拟额度和原生 Avalonia 窗口复现紧凑面板。两项 codex.primary、Gemini 5h 与 Weekly 共四条旧数字配置在悬停后只显示两个额度组件，CPU 和内存维持原样。原六条记录均保留。另测隐藏、单窗口缺失、完整 Provider 卡片与分组筛选。
- [悬停面板](screenshots/v0.4.1/hover.png) 和 [AI 设置页](screenshots/v0.4.1/AI.png) 由 Windows 原生视觉树导出。重放命令为 `dotnet run --file scripts/QuotaSmoke.cs -c Release -- artifacts/v041-ui`。
- 本次未调用真实账号查询。悬停测试通过应用事件处理路径触发。macOS 手工桌面验收 NotRun。两平台包未签名，macOS 未公证。
