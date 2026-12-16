# DesktopPet Monitor v0.6.0

### 流量监控

- 桌宠启动后累计本次下载、上传和总量，退出清零。悬停面板和托盘均可点击「查询流量」。应用列表支持搜索和按流量排序。
- Windows 普通权限可查看当前 TCP 连接及代理匹配。点击「授权采集应用用量」后开始按应用累计 TCP 和 UDP 用量。可保存「启动时请求应用流量权限」，下次启动即请求授权。授权前的用量无法追溯。
- 显式代理按 IP 和端口匹配，显示匹配到的用量。未匹配不保证直连，透明代理、TUN 和自动配置可能遗漏。macOS 采用进程采样，代理显示未知。虚拟网卡或代理转发可能造成重复统计。

### Session traffic

Open Traffic from the tray or dashboard for totals and app snapshots. Windows users can enable app byte metering with a separate collector and opt into startup prompts. Before approval the app list shows active TCP connections. Proxy badges identify explicit endpoint matches only. macOS samples process counters and shows proxy use as unknown. Traffic summaries stay in memory until exit.

Both builds are unsigned. The macOS ARM64 build is not notarized. Manual macOS verification and the interactive Windows UAC handoff remain untested. See docs/ACCEPTANCE.md for test coverage and DISTRIBUTION.md for artwork credits.
