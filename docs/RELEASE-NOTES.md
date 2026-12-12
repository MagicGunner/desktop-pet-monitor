# DesktopPet Monitor v0.4.2

- AI 额度改为按需查询。鼠标悬停仅展示本次运行中上次刷新的结果，点击面板右上角的刷新按钮或设置 → AI 中的刷新按钮才调用已启用的服务。移除旧版轮询开关和间隔。启动、固定面板、后台运行和重复悬停均不触发查询。
- Windows 桌宠、监控面板和设置窗口不再占用任务栏。点击系统托盘中的桌宠图标可打开设置，右键菜单提供显示、隐藏与退出。托盘图标可能位于系统折叠菜单中。
- 保留对称额度环、本地重置倒计时、系统监控、邮件后台同步及提醒。macOS 应用包使用菜单栏模式。

AI quota is refreshed only on a manual click. The pet, dashboard and settings stay off the Windows taskbar. Use the tray icon to reopen settings or exit. Email, reminders and system monitoring continue as before.

Both self-contained ZIPs are unsigned. The macOS ARM64 app is not notarized. Manual macOS menu bar and Dock verification is pending.
