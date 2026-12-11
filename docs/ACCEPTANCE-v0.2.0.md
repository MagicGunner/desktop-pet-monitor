# v0.2.0 验收记录

2026-12-11。Windows 为主要验收平台；保留 Avalonia/.NET 10/C#/MVVM 和全部 macOS 适配、发布配置。macOS 专属桌面行为仍为「待验证」，不要求人工验收。

## 已完成验证

| 项目 | 结果 | 实际证据与范围 |
|---|---|---|
| Windows Release 构建 | Pass | 0 warnings / 0 errors |
| 自动测试 | Pass | 33 项：原有监控/Provider/规则，加 PNG 服务、播放引擎、编辑器回归测试 |
| PNG 文件夹、ZIP、多文件导入 | Pass | 自动测试；Windows 原生 ZIP 选择器实际导入测试角色 |
| 损坏帧隔离 | Pass | ZIP 含 broken.png，界面明确提示；3 个健康帧立即预览 |
| Alpha、自然排序、混合尺寸、静态图 | Pass | 真 PNG 像素与字节测试；1/2/10 排序、混合尺寸提示、单帧播放 |
| 热替换与动作配置 | Pass | 同一进程用动作目录替换 Idle：3 帧绿色变为 8 帧橙色，未重新编译；保留 FPS=12 |
| 单帧查看与顺序 | Pass | UI 选择第2帧暂停；前移后 pet.json 第一帧为0002.png、第二帧0001.png |
| 暂停/继续、FPS、速度、循环/单次、优先级/回退、角色切换 | Pass | 确定性播放测试；UI 完整动画和单帧查看 |
| 重启恢复 | Pass | 自包含应用重启恢复 Gemini PNG Test、8帧动作与12 FPS；Widgets名称CPU Live恢复 |
| 设置、Pets、Widgets、AI 视觉 | Pass | Windows 实际运行；截图见 screenshots/v0.2 |
| 深色/浅色、中英文 | Pass | 实际切换并检查；English 和中文/English 标签 |
| 窗口缩放 | Pass | 640×500、1120×820、最大化及还原；卡片换列、纵向滚动、固定保存区 |
| 高 DPI 架构 | Preserved | 使用 Avalonia 原生布局与DIP；本机当前显示环境已验证，额外DPI档位/多显示器长期测试未执行 |
| Widgets 实时数据与编辑 | Pass | CPU/内存/时间实时显示；编辑名称立即更新预览、保存并重启恢复；顺序/预设/宽高/字体/颜色/格式/显示配置保留 |
| AI 额度 | Pass | 实际官方 Codex/Antigravity CLI 返回额度窗口；错误路径显示Unavailable，无伪造0%；真0额度由解析测试保留 |
| Windows 自包含包 | Pass | package.ps1；包内 --self-test / --smoke-ui 返回0；实际打开设置与预览 |
| Windows/macOS 自动化 | Pass | 最终PR 48776677258、main 48777072590、正式Release 48777083127：双平台测试、打包和本机启动检查通过 |
| 公开下载包验证 | Pass | 48777446453：重新下载两个平台包，SHA-256均匹配；下载的Windows程序 --self-test / --smoke-ui 返回0 |
| macOS Spaces/全屏/菜单栏/穿透人工验收 | 待验证 | 按用户决策不阻塞本次Windows优先发布 |

## 独立审查与修复

正式发布：[v0.2.0](https://github.com/MagicGunner/desktop-pet-monitor/releases/tag/v0.2.0)，发布提交 `b6c8f64d760445b1083052e8aee3e6fafac5c677`，经审查的 [PR #1](https://github.com/MagicGunner/desktop-pet-monitor/pull/1) 已合并。

[原生发布流水线](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48777083127) 与 [公开下载验证](https://github.com/MagicGunner/desktop-pet-monitor/actions/runs/48777446453) 均成功。

| 正式公开资产 | SHA-256 |
|---|---|
| Windows x64 ZIP | `57c6865b67e32ad400060ba85d9966da81984ddb5194a89319e4ce90c92bf226` |
| macOS ARM64 ZIP | `13ffa173c93aba0d9857c55891556527fb2e2975eafc163ef9b374d8e8ae31ff` |

独立只读审查发现并修复4项真实缺陷：窄长图片仅限制宽度造成过大解码缓存、默认动作被Idle覆盖、坏帧情况下重排索引错位、动作目录枚举绕过异步错误处理。复审确认闭环，未发现新增P1/P2。

回归测试覆盖1×4096、256×4096、4096×1 PNG的实际解码尺寸与透明度；主宠、预览和缩略图最长边均有界。编辑器测试覆盖坏帧排序、目录不存在时的错误反馈、激活事件与持久化。资源路径/ZIP穿越、坏配置隔离、失败替换保留原清单、重复导入隔离也有测试。

UI 来自独立工作树，先冻结共享接口，再独立提交和审查集成。Antigravity 官方CLI因额度耗尽未产出UI；用户明确授权后由Codex接手。未将Codex实现冒称Antigravity交付。

## 截图与隐私

截图仅保存经过检查的应用窗口，使用项目自绘演示角色与隔离验收数据。公开AI截图使用故意不存在的测试CLI路径，展示失败与未配置状态，不包含用户真实额度、凭据或个人资源。完整数据目录、CLI会话日志与测试输入未提交。

- main-pet.png（透明桌宠、实时监控；实际拖动验证）
- settings-dark.png / settings-light.png / settings-english.png
- settings-small.png
- animation-studio.png
- widgets.png
- ai-states.png

## 保留边界

GPU/温度无可靠数据时明确不可用；外部AI任务生命周期尚无可靠订阅，不伪造任务开始/完成。通知为应用浮层，签名/Apple公证未配置；开机启动注销重启、多显示器长期驻留和额外DPI档位仍需后续专项测试。PNG是本次序列格式，GIF/WebP动画未实现。软件更新不覆盖用户资源。
