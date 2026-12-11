# Antigravity 专项任务：DesktopPet Monitor UI 全面美化

在当前独立 UI 工作树直接完成实现和提交，不要只交设计计划。先阅读 docs/UI-CONTRACT.md，检查当前工作目录、分支、git 状态。只修改本 UI 工作树，绝不修改 D:/00-Code/Desktop-Pet 中的 Codex 工作树。不推送、不合并主分支。不得重写动画、监控、AI Provider 核心。

技术：.NET 10、C#、Avalonia UI、MVVM、CommunityToolkit.Mvvm。默认深色，支持浅色；蓝/青强调色，卡片布局、适度圆角、统一字体/控件高度/边距，简洁现代专业。避免过多渐变、发光、阴影及装饰。保持中英文和 Windows/macOS 兼容，无新增大型依赖。

## 全部必做页面

1. 桌宠主界面：透明宠物为主体，CPU/内存简洁卡片，Codex/Antigravity 分区，额度进度/百分比/重置倒计时，AI 状态区分，紧凑/展开和组件显示选项。不得给宠物加不透明背景图片。保留托盘、拖动、穿透、锁定、启动设置。
2. 设置：General/Pets/Widgets/AI/Rules/About 统一侧边或顶部导航。全页面滚动，无水平文字溢出或控件覆盖；长路径换行/省略且可复制；双语对齐；固定保存按钮、成功/失败反馈。支持窗口缩放、高 DPI、悬停和键盘导航。设置与桌宠风格一致。
3. Pets：缩略图、名称、当前启用/默认标识、动作数；添加/删除/切换/导入、卡片预览。Bundled 只读，用户导入可编辑。
4. PNG 动画管理：左侧角色/导入，中间完整动画预览+动作选择+播放暂停重播，右侧 FPS/循环/速度/缩放/偏移/优先级/帧数/导入替换。底部帧列表、当前帧、单帧预览、帧重排。角色文件夹/ZIP/多 PNG 新角色、单动作文件夹/多 PNG 替换或新增动作、删除动作都必须有可发现入口。导入替换后立即刷新。不硬编码资源路径。调用既有 PetEditorViewModel、AnimationPreview；不得另造引擎。
5. Widgets 可视化编辑器：可用监控项、当前面板实时预览、选中组件属性。添加/删除/排序/拖动/宽高/显示名称/字体/颜色/格式/显示隐藏。预览 CPU/Memory/GPU/Codex/Antigravity/时间；绑定真实 vm.Metrics，未获取显示不可用，不能假数据。保留布局预设。
6. AI：Codex/Antigravity 启用、CLI 路径选择/复制、查询间隔、刷新、连接状态、最近更新、错误、所有可用额度窗口和模型组。正常/查询中/获取失败/未配置/过期有不同标识；失败绝不显示 0%。保留现有数据获取逻辑。

## 验证与交付

必须执行 dotnet build DesktopPetMonitor.sln 和 dotnet test DesktopPetMonitor.sln；实际运行 Windows GUI（--settings，使用 DESKTOPPET_DATA_DIR 指向工作树 artifacts 中隔离目录），验证暗/亮主题、中/英文及小/大窗口，不得覆盖用户真实配置。截图只包含应用窗口，不包含桌面/用户隐私。不要误关用户其他应用进程。macOS 专属行为标记待验证，不需要等 Mac。

提交 docs/UI-DELIVERY.md：设计说明、修改文件清单、实际验证结果和截图路径、所有未完成项。截图可以留 artifacts/ui-screenshots（不要提交包含用户信息的截图）。完成 Git commit 后最终返回 Commit ID、文件清单及验收报告。未实测的项目如实标记 NotRun，不可用测试通过替代视觉验收。

若 CLI 不能调用桌面截图工具，完成可完成的 UI 和构建测试，记录该限制，由 Codex 在集成审查时实际截图验收；不得谎称已截图。允许工作树内代码及构建命令，无需停留在计划阶段。
