# DesktopPet Monitor v0.6.0

2026-12-16 · [v0.5.0 验收归档](ACCEPTANCE-v0.5.0.md)

- Windows 本机 Release 构建 0 警告、0 错误，自动化测试 97 项通过，0 跳过。验证网卡重连与计数器回退、IPv4/IPv6 TCP 和 UDP 事件解析、代理匹配与混合流量、进程汇总、macOS 样本解析。
- Windows 普通权限使用隔离数据目录运行 scripts/QuotaSmoke.cs。从悬停面板点击查询，进入流量页并再次查询，显示 18 个应用条目并识别到显式代理端点。未授权时只显示连接数。流量查询未触发 AI 额度请求。角色切换和额度圆环回归通过。应用列表和截图保留在本机。
- [双平台 CI](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/49714078549) 在 a2ba7bd 上通过。Windows 作业强制执行真实 ETW 回环测试，使用临时监听端口作为指定匹配端点，验证应用上行至少 8192 字节、下行至少 1024 字节、匹配合计至少 9216 字节。此测试验证端点分类，不验证真实代理的转发。Windows x64 和 macOS ARM64 均完成打包、原生自检和界面启动检查。
- NotRun 包括 Windows 交互式 UAC 提示与跨权限进程联调、macOS 手工桌面及实际 nettop 数据核对。macOS 代理路径显示未知。透明代理和 TUN 无法可靠识别。两套包未签名，macOS 未公证。
