# 数据与隐私 · Data and privacy

默认使用系统 ApplicationData 下的 DesktopPetMonitor 目录。Windows 通常是 %APPDATA% 下的 DesktopPetMonitor。测试可用 DESKTOPPET_DATA_DIR 指向独立目录。请勿在同一数据目录同时运行多份程序。

流量监控在本机内存中累计，退出清零。Windows 使用网卡计数器、活动 TCP 表或获授权的 ETW 网络事件。进程名、用量和代理匹配结果只在本机展示。采集器临时比较对端 IP 和端口与系统显式代理及 HTTP_PROXY、HTTPS_PROXY、ALL_PROXY 配置，不查询 DNS、不读取数据包正文、不保存连接明细、不上传用量。独立授权进程通过本机命名管道传递汇总，随主程序退出。macOS 通过 nettop 读取进程计数。设置文件记录启动权限偏好与网速显示选项。请勿公开包含私人应用列表的截图。

Traffic totals and per-app summaries stay in local memory. The collector compares endpoints to explicit proxy settings without recording browsing history or inspecting payloads. Startup permission and speed display preferences persist.

本机 IP 由系统网卡读取。点击「查询公网 IP」或「开始测速」才会连接 speed.cloudflare.com。Cloudflare 可看到出口 IP 和常规 HTTPS 请求信息。测速使用随机生成的数据，不上传本机文件、网卡清单或应用流量记录。地址和测速结果不写入配置，复制后会进入系统剪贴板。离开流量页或关闭设置会取消测试。

Local IP addresses come from the OS. Public IP lookup and speed tests contact Cloudflare only on request. The service sees the outgoing IP. Upload tests use random bytes. Addresses and test results are not saved by the app.

- 原有 settings.json、pets 和新模块分开。assistant-v1.json 在同一次写入中保存账号配置、过滤规则、增量游标、每账号最近 4096 个消息 ID、提醒、执行结果、延后计划和最近 500 条通知。采用临时文件和原子替换，前一份快照保留在 .bak。损坏快照另存 .invalid 并尝试恢复备份。
- 普通数据文件和导出的提醒是明文，可能包含邮箱地址、主题、发件人、服务商链接或个人日程。收紧通知隐私只影响新记录。删除和清空后，旧记录可能仍在上一份备份或损坏快照中。不要公开上传数据目录、诊断日志或个人截图。
- 授权码、客户端密钥和 OAuth 访问及刷新令牌使用 Windows 当前用户 DPAPI 保护的二进制文件或 macOS Keychain。凭据按数据目录、账号和连接目标隔离，不写入上述 JSON 或日志。移动目录、更换电脑或切换系统用户后需要重新授权。
- 邮件通过 HTTPS 与服务商直接通信或使用加密 IMAP。默认只读收件箱。应用不读取附件或正文，不执行邮件内容，不调用 AI 分析邮件，不自动访问邮件中的链接。OAuth 登录使用默认浏览器和仅监听回环的临时端口。
- 通知使用应用内窗口。本机锁屏或屏幕共享时可使用隐藏主题、仅未读数或关闭通知。应用完全退出后不会继续检查邮件或提醒。

Metadata, schedules, notification history and backups are local plaintext. Protect them like your mail. Passwords and OAuth tokens are kept separately under Windows current-user DPAPI or macOS Keychain. Mail goes directly to the configured provider. The application requests read-only metadata and never sends mail or runs message contents.
