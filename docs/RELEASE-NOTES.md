# DesktopPet Monitor v0.4.0

## 邮件助手与自定义提醒

- 新增 Gmail、Outlook / Microsoft 365、加密 IMAP 的只读收件箱同步。首次连接不提醒历史邮件，账号分别设置同步间隔、过滤和隐私模式。
- 新增一次、每天、每周、每月、间隔和限定时段六类日程。可导出恢复，支持独立延后和错过提醒的补偿策略。
- 通知中心统一处理邮件和提醒。新增桌宠动作回退、未读邮件、下次提醒和待处理提醒组件。隐藏桌宠后后台服务继续运行。

## Installation

Extract the entire Windows x64 ZIP and run DesktopPet.App.exe. On Apple silicon, extract the macOS ARM64 ZIP and move DesktopPetMonitor.app to Applications. Both packages are self-contained and unsigned. The macOS app is not notarized.

Email is opt-in. Configure a desktop OAuth client for Gmail or Microsoft, or an IMAP app password. Read [email setup](https://github.com/MagicGunner/desktop-pet-monitor/blob/v0.4.0/docs/EMAIL.md), [reminders](https://github.com/MagicGunner/desktop-pet-monitor/blob/v0.4.0/docs/REMINDERS.md) and [privacy](https://github.com/MagicGunner/desktop-pet-monitor/blob/v0.4.0/docs/PRIVACY.md).

Windows native UI and automated Windows/macOS builds were tested with isolated data. Gmail and Graph used simulated HTTP. IMAP used a local TLS server. Live account sign-in, IMAP client link handling and manual macOS desktop acceptance remain unverified. No client registration, account or personal assets are bundled.
