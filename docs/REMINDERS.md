# 自定义提醒 · Reminders

在 Settings → Reminders 选择「新提醒」。输入标题、内容，设置时区、起始日期和时间，保存。日期用 yyyy-MM-dd，时间用 24 小时 HH:mm。列表中的下次提醒按本机时区显示。编辑时按新设置重新计算下一次时间。

| 类型 | 计算方式 |
| --- | --- |
| 一次 | 只在指定日期和时间触发一次。完成或跳过后结束。 |
| 每天 | 每个日历日的同一个当地时刻。 |
| 每周 | 选定的一个或多个星期几，可选周一至周五。 |
| 每月 | 指定 1 至 31 日。日期不存在时选择跳过或月末最后一天。 |
| 间隔 | 从开始时刻算起每隔若干分钟或小时。全天连续计算。 |
| 限定时段 | 在选定星期、开始日期与可选结束日期之间，每天从开始时刻起按间隔计算，包含恰好落在结束时刻的提醒。跨午夜请分两条设置。 |

例子：周一至周五 09:00～18:00 每小时活动一次。创建限定时段提醒，选工作日，输入 09:00 和 18:00，间隔填 1 小时。每天首次在 09:00，末次在 18:00。

- 区间包含起止日期。日历提醒以选定时区为准，夏令时跳过的时刻移至首个有效分钟，重复时刻只触发较早的一次。连续间隔按实际经过时间计算。
- 默认跳过重启前错过的提醒，运行中允许 30 秒调度宽限。可选择恢复后提醒一次，同一提醒的积压时刻合并。系统睡眠和退出时应用无法推送，重新运行时读取保存的下一次时间。
- 通知气泡可完成、跳过、关闭或延后 5、10、15、30 分钟。延后单独保存，原周期继续。关闭气泡后可从托盘或 Settings → Notifications 再处理。清空历史会跳过尚未处理的记录，已安排的延后计划保留。
- 默认优先级 10，邮件 50，重要提醒可设为 80 并填写 Warning 动作。正在手动交互时气泡稍候。未提供 Mail 或 Reminder 动作时使用 Interaction，仍缺失则使用角色的空闲回退。关闭气泡与动作后仍有历史记录，可独立选择声音。
- 在 Widgets 添加 Unread emails、账号地址、Next reminder 或 Pending reminders。显示中的倒计时每秒刷新。未处理提醒只统计待处理的日程通知。
- 隐藏桌宠、隐藏面板和关闭设置均保留服务。托盘 Exit 完全退出。General 可设置登录后启动。
- **导出**生成包含提醒和延后计划的 JSON。**恢复**合并缺失的 ID，保留当前同 ID 计划。导出不含邮箱、通知历史或凭据。卸载或换机前请备份并妥善保护文件。

## English quick start

Choose **Reminders → New reminder**. Select once, daily, weekly, monthly, continuous interval or a weekday time window. Enter local times in the selected time zone. Use **Notify once on resume** for important work. Close a bubble to keep it pending, or snooze without shifting its schedule. Export before uninstalling. Restore merges missing IDs. Closing Settings or hiding the pet keeps services active until you exit from the tray.
