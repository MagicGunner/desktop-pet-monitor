# DesktopPet Monitor v0.4.2

2026-12-12 · [v0.4.1 验收归档](ACCEPTANCE-v0.4.1.md)

- Windows Release 构建与 76 项测试通过。覆盖旧配置轮询开关失效、并发刷新合并、禁用服务、缓存保留与窗口到期。
- 首轮 macOS CI 在刷新并发测试中发现前一次查询刚结束时再次刷新可能被合并。现已改为先清除进行中的查询记录，再通知等待方完成。保留原断言，Windows 完整套件和原生窗口测试复测通过。
- 使用临时数据目录、两套计数型模拟 Provider 和真实 Avalonia 窗口运行 `dotnet run --file scripts/QuotaSmoke.cs -c Release -- artifacts/v042-ui`。启动和首次悬停均为 0 次请求，点击面板刷新后每个 Provider 累计 1 次。再次悬停及打开 AI 设置仍为 1 次，点击设置刷新后为 2 次，隐藏并再显示桌宠仍为 2 次。
- Windows 检查了桌宠、面板和设置各自的 ShowInTaskbar、原生窗口 owner、扩展样式及应用的托盘注册数。均未设置 WS_EX_APPWINDOW，均有 owner，应用只注册了一个托盘图标。测试通过窗口事件及按钮事件触发。
- [首次悬停](screenshots/v0.4.2/before-refresh.png) · [手动刷新后](screenshots/v0.4.2/hover.png)
- 未使用真实账号。macOS 发行包启用 LSUIElement。macOS 实机菜单栏和 Dock 行为、不同系统托盘折叠策略的人工验证均为 NotRun。两个包未签名，macOS 未公证。
