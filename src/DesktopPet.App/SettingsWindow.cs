using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;

public sealed partial class SettingsWindow : Window
{
    readonly MonitorViewModel vm;
    readonly PetWindow pet;
    Func<Task>? saveEditor;
    readonly TextBlock message = new() { TextWrapping = TextWrapping.Wrap };

    public SettingsWindow(MonitorViewModel vm, PetWindow pet)
    {
        this.vm = vm;
        this.pet = pet;
        Title = "DesktopPet Monitor · Settings";
        ShowInTaskbar = false;
        Width = 1120;
        Height = 820;
        MinWidth = 640;
        MinHeight = 500;

        var size = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--settings-size=", StringComparison.Ordinal))?[16..].Split('x');
        if (size is { Length: 2 } &&
            int.TryParse(size[0], out var width) &&
            int.TryParse(size[1], out var height) &&
            width is >= 640 and <= 3840 &&
            height is >= 500 and <= 2160)
        {
            Width = width;
            Height = height;
        }

        BuildShell();
        Closed += (_, _) =>
        {
            foreach (var close in cleanup) close();
            cleanup.Clear();
        };
    }

    static StackPanel Column(double spacing = 10) => new() { Spacing = spacing };

    TextBlock Text(string value) => new()
    {
        Text = value,
        Foreground = Palette.TextPrimary,
        TextWrapping = TextWrapping.Wrap,
    };

    TextBlock Caption(string value) => new()
    {
        Text = value,
        FontSize = 12,
        Foreground = Palette.TextMuted,
        TextWrapping = TextWrapping.Wrap,
    };

    Button Button(string label, Action action) => StyledButton(label, action);

    void Check(StackPanel p, string label, bool value, Action<bool> set, string? hint = null) =>
        Toggle(p, label, value, set, hint);

    TextBox Input(StackPanel p, string label, string value, Action<string> set, string? placeholder = null)
    {
        var field = Column(4);
        field.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Palette.TextMuted, TextWrapping = TextWrapping.Wrap });
        var t = new TextBox { Text = value, PlaceholderText = placeholder ?? "", MinHeight = 34 };
        t.TextChanged += (_, _) => set(t.Text ?? "");
        field.Children.Add(t);
        p.Children.Add(field);
        return t;
    }

    void Number(StackPanel p, string label, double value, double min, double max, Action<double> set, double increment = 1)
    {
        var field = new Grid { ColumnDefinitions = new ColumnDefinitions("*,126"), ColumnSpacing = 12 };
        var text = new TextBlock
        {
            Text = label,
            Foreground = Palette.TextPrimary,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        field.Children.Add(text);
        var n = new NumericUpDown
        {
            Value = (decimal)Math.Clamp(value, min, max),
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Increment = (decimal)increment,
            MinHeight = 34,
        };
        n.ValueChanged += (_, _) => { if (n.Value is decimal v) set((double)v); };
        Grid.SetColumn(n, 1);
        field.Children.Add(n);
        p.Children.Add(field);
    }

    async void Save()
    {
        try
        {
            if(saveEditor!=null){await saveEditor();return;}
            if (vm.PetEditor.IsBusy)
            {
                SetMessage(L("请等待当前资源操作完成", "Wait for the current resource operation"), MessageTone.Warning);
                return;
            }
            if (currentPage == "Pets" && vm.PetEditor.CanEdit)
            {
                SetMessage(L("正在保存角色配置…", "Saving character configuration…"), MessageTone.Working);
                await vm.PetEditor.SaveAsync();
                if (!vm.PetEditor.LastOperationSucceeded)
                {
                    SetMessage(vm.PetEditor.Status, MessageTone.Error);
                    return;
                }
            }
            vm.Save();
            pet.Apply();
            SetMessage(L("所有设置已保存", "All settings saved"), MessageTone.Success);
        }
        catch (Exception e)
        {
            SetMessage(L("保存失败", "Save failed") + ": " + e.Message, MessageTone.Error);
        }
    }

    StackPanel Section(string title, string? subtitle = null)
    {
        var p = Column(10);
        var header = new StackPanel { Spacing = 2 };
        header.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextPrimary,
        });
        if (!string.IsNullOrEmpty(subtitle))
        {
            header.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 11,
                Foreground = Palette.TextMuted,
                TextWrapping = TextWrapping.Wrap,
            });
        }
        p.Children.Add(header);
        p.Children.Add(Divider());
        return p;
    }

    Control General()
    {
        var s = vm.Settings;

        var appearance = Section(
            L("外观", "Appearance"),
            L("主题与桌宠显示比例", "Theme and companion visual scale"));
        Toggle(appearance, L("浅色主题", "Light theme"), s.LightTheme, v =>
        {
            s.LightTheme = v;
            pet.Apply();
            BuildShell();
        });
        Toggle(appearance, L("紧凑面板模式", "Compact panel mode"), s.CompactMode, v => s.CompactMode = v,
            L("将悬停监控面板压缩至约 280px 宽", "Tightens the hover dashboard to ~280px width"));
        Number(appearance, L("桌宠缩放 %", "Pet scale %"), s.Scale * 100, 25, 300, v => s.Scale = v / 100);
        Number(appearance, L("桌宠透明度 %", "Pet opacity %"), s.Opacity * 100, 20, 100, v => s.Opacity = v / 100);

        var panel = Section(
            L("悬停与监控面板", "Hover & monitor panel"),
            L("控制面板呼出、固定与边缘自动定位", "Panel reveal, pinning, and automatic screen-edge placement"));
        Toggle(panel, L("启用监控面板", "Enable monitor panel"), s.PanelVisible, v => s.PanelVisible = v);
        Toggle(panel, L("悬停桌宠时显示", "Show on hover"), s.PanelOnHover, v =>
        {
            s.PanelOnHover = v;
            if (v && s.ClickThrough)
            {
                s.ClickThrough = false;
                BuildShell();
            }
        }, L("默认仅显示桌宠，鼠标移入后展开面板", "Shows pet only by default; expands on hover"));
        Toggle(panel, L("固定面板", "Pin panel"), s.PanelPinned, v => s.PanelPinned = v);
        Toggle(panel, L("优先在左侧显示", "Prefer left side"), s.PanelLeft, v => s.PanelLeft = v,
            L("空间不足时自动切换至屏幕另一侧", "Automatically flips to the opposite side near screen edges"));
        Number(panel, L("移出隐藏延迟 (ms)", "Hide delay (ms)"), s.PanelHideMilliseconds, 100, 5000, v => s.PanelHideMilliseconds = (int)v, increment: 50);
        Number(panel, L("默认面板宽度 (px)", "Panel width (px)"), s.PanelWidth, 240, 380, v => s.PanelWidth = (int)v, increment: 10);
        panel.Children.Add(Caption(L("悬停仅显示上次结果。点击面板右上角的刷新按钮查询 AI 额度。", "Hover shows cached quotas. Click Refresh in the panel to query AI usage.")));

        var interaction = Section(
            L("桌宠交互", "Interaction"),
            L("窗口置顶、拖拽锁定与休眠行为", "Topmost, drag lock, click-through, and idle sleep"));
        Toggle(interaction, L("始终置顶", "Always on top"), s.Topmost, v => s.Topmost = v);
        Toggle(interaction, L("锁定桌宠位置", "Lock pet position"), s.Locked, v => s.Locked = v);
        Toggle(interaction, L("鼠标穿透", "Click-through"), s.ClickThrough, v =>
        {
            s.ClickThrough = v;
            if (v)
            {
                s.PanelOnHover = false;
                BuildShell();
            }
        }, L("开启后可通过系统托盘「显示」恢复点击", "Restore pointer input anytime via tray Show"));
        Number(interaction, L("无操作休眠 (秒)", "Idle sleep after (s)"), s.SleepAfterSeconds, 10, 86400, v => s.SleepAfterSeconds = (int)v, increment: 30);

        var dock = Section(L("闲置贴边", "Idle docking"),
            L("点击或悬停片刻回到原位。设置窗口打开时暂停计时。", "Click or hover briefly to return. The timer pauses while settings are open."));
        Toggle(dock, L("自动收起桌宠", "Dock when inactive"), s.AutoDock, v => s.AutoDock = v);
        Number(dock, L("闲置时长 (秒)", "Dock after (s)"), s.DockAfterSeconds, 5, 86400, v => s.DockAfterSeconds = (int)v, increment: 15);
        dock.Children.Add(Caption(L("边缘或角点", "Edge or corner")));
        var edge = new ComboBox
        {
            ItemsSource = new[] { L("底部", "Bottom"), L("左侧", "Left"), L("右侧", "Right"), L("顶部", "Top"),
                L("左上角","Top left"),L("右上角","Top right"),L("左下角","Bottom left"),L("右下角","Bottom right") },
            SelectedIndex = (int)s.DockEdge,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        dock.Children.Add(edge);
        Number(dock, L("沿边位置 %", "Position along edge %"), s.DockPositionPercent, 0, 100, v => s.DockPositionPercent = (int)v, increment: 5);
        var alongEdge=dock.Children.Last();
        alongEdge.IsVisible=edge.SelectedIndex<4;
        edge.SelectionChanged += (_, _) =>
        {
            if(edge.SelectedIndex<0)return;
            s.DockEdge=(DockEdge)edge.SelectedIndex;
            alongEdge.IsVisible=edge.SelectedIndex<4;
        };
        Number(dock, L("收起后大小 %", "Docked size %"), s.DockSizePercent, 25, 90, v => s.DockSizePercent = (int)v, increment: 5);
        dock.Children.Add(Caption(L("位置从左或上开始计算。使用 Hidden 动作，缺少时依次使用 Sleep、Idle。托盘菜单可立即贴边。",
            "Position starts at the left or top. Hidden falls back to Sleep, then Idle. Try Dock now in the tray menu.")));

        var performance = Section(
            L("性能与动画", "Performance & animation"),
            L("渲染帧率上限与系统采样频率", "Render cap and system metric polling"));
        Number(performance, L("全局动画速度 %", "Animation speed %"), s.Speed * 100, 10, 400, v => s.Speed = v / 100, increment: 10);
        Number(performance, L("渲染刷新上限 (FPS)", "Render FPS cap"), s.Fps, 1, 60, v => s.Fps = (int)v);
        Number(performance, L("系统指标采样间隔 (秒)", "Sampling interval (s)"), s.SampleSeconds, 1, 60, v => s.SampleSeconds = (int)v);
        performance.Children.Add(Caption(L("各动作的独立帧率可在「角色」页面单独设置。", "Configure per-action FPS individually on the Pets page.")));

        var startup = Section(
            L("系统与语言", "System & language"),
            L("界面语言与开机启动配置", "Display language and OS startup"));
        startup.Children.Add(new TextBlock { Text = L("界面语言", "Interface language"), FontSize = 12, Foreground = Palette.TextMuted });
        var language = new ComboBox
        {
            ItemsSource = new[] { "中文 / English", "English" },
            SelectedIndex = s.Language == "en" ? 1 : 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        language.SelectionChanged += (_, _) =>
        {
            s.Language = language.SelectedIndex == 1 ? "en" : "zh";
            pet.Apply();
            BuildShell();
        };
        startup.Children.Add(language);
        startup.Children.Add(EqualRow(
            StyledButton(L("启用开机启动", "Enable startup"), () => Startup(true)),
            StyledButton(L("关闭开机启动", "Disable startup"), () => Startup(false))));
        startup.Children.Add(Caption(L("关闭设置窗口不会退出桌宠。macOS 专属桌面行为待验证。", "Closing settings keeps your pet running. macOS desktop-specific behavior is pending verification.")));

        var network=Section(L("网速显示","Live speed"),
            L("在悬停面板和任务栏模式下显示。测速与 IP 地址在「流量」页。","Shown on the dashboard and taskbar. Open Traffic for IP and speed tests."));
        Toggle(network,L("下载速度","Download speed"),s.ShowDownloadSpeed,v=>s.ShowDownloadSpeed=v);
        Toggle(network,L("上传速度","Upload speed"),s.ShowUploadSpeed,v=>s.ShowUploadSpeed=v);
        if(OperatingSystem.IsWindows())
        {
            var taskbar=Section(L("任务栏停靠","Taskbar"),
                L("覆盖任务栏空白处，暂停闲置贴边。任务栏不可见时停在工作区底部。","Floats over the taskbar and pauses idle docking. Falls back to the workspace bottom."));
            Toggle(taskbar,L("停靠到任务栏","Dock to taskbar"),s.TaskbarMode,v=>s.TaskbarMode=v);
            Number(taskbar,L("沿任务栏位置 %","Taskbar position %"),s.TaskbarPositionPercent,0,100,v=>s.TaskbarPositionPercent=(int)v);
            taskbar.Children.Add(Caption(L("循环待机动作","Loop animation")));
            var choices=new ComboBox{HorizontalAlignment=HorizontalAlignment.Stretch};
            bool loading=false;
            void UpdateActions()
            {
                loading=true;
                var actions=pet.TaskbarActions;
                choices.ItemsSource=actions;
                choices.SelectedItem=actions.Contains(s.TaskbarAction)?s.TaskbarAction:actions.FirstOrDefault(x=>x=="Idle")??actions.FirstOrDefault();
                loading=false;
            }
            choices.SelectionChanged+=(_,_)=>{if(!loading && choices.SelectedItem is string name)s.TaskbarAction=name;};
            pet.TaskbarActionsChanged+=UpdateActions;
            cleanup.Add(()=>pet.TaskbarActionsChanged-=UpdateActions);
            UpdateActions();
            taskbar.Children.Add(choices);
            taskbar.Children.Add(Caption(L("左键查看流量，右键设置。也可从托盘切回桌面。","Click for traffic, right-click for settings. Switch back from the tray.")));
            return ColumnsWithLimit(2,Card(appearance),Card(taskbar),Card(network),Card(dock),Card(panel),Card(interaction),Card(performance),Card(startup));
        }
        return ColumnsWithLimit(2,Card(appearance),Card(network),Card(dock),Card(panel),Card(interaction),Card(performance),Card(startup));
    }

    void Startup(bool enabled)
    {
        try
        {
            StartupService.Set(enabled);
            SetMessage(enabled
                ? L("已启用开机启动", "Startup enabled")
                : L("已关闭开机启动", "Startup disabled"), MessageTone.Success);
        }
        catch (Exception e)
        {
            SetMessage(e.Message, MessageTone.Error);
        }
    }

    Control Rules()
    {
        var general = Section(
            L("联动与提醒", "Rules & notifications"),
            L("当系统负载或 AI 额度触发阈值时自动切换桌宠状态", "Switch pet state and notify when metrics cross thresholds"));
        Toggle(general, L("启用状态联动", "Enable rules"), vm.Settings.RulesEnabled, v => vm.Settings.RulesEnabled = v);
        Toggle(general, L("启用应用内提醒", "In-app notifications"), vm.Settings.Notifications, v => vm.Settings.Notifications = v);
        Toggle(general, L("播放提醒音", "Notification sound"), vm.Settings.Sound, v => vm.Settings.Sound = v);
        Number(general, L("免打扰开始小时 (0-23)", "Quiet start hour"), vm.Settings.QuietStart, 0, 23, v => vm.Settings.QuietStart = (int)v);
        Number(general, L("免打扰结束小时 (0-23)", "Quiet end hour"), vm.Settings.QuietEnd, 0, 23, v => vm.Settings.QuietEnd = (int)v);
        general.Children.Add(StyledButton(L("添加内存用量规则", "Add memory rule"), () =>
        {
            vm.Settings.Rules.Add(new() { Metric = "memory", Threshold = 85, State = PetState.Warning });
            ShowPage("Rules");
        }));

        var cards = new List<Control> { Card(general) };
        foreach (var r in vm.Settings.Rules)
        {
            var p = Column(10);
            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
            var summary = new TextBlock
            {
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Foreground = Palette.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            };
            header.Children.Add(summary);
            var stateBadge = new ContentControl();
            Grid.SetColumn(stateBadge, 1);
            header.Children.Add(stateBadge);
            void UpdateSummary()
            {
                summary.Text = $"{r.Metric}  {(r.Below ? "<" : ">")}  {r.Threshold:0.#}";
                var warning = r.State == PetState.Warning;
                stateBadge.Content = UiTheme.Badge($"→ {r.State}",
                    warning ? Palette.Warning : Palette.AccentBright,
                    warning ? Palette.WarningSoftBg : Palette.AccentSoftBg);
            }
            UpdateSummary();

            p.Children.Add(header);
            p.Children.Add(Divider());
            var metric = new ComboBox
            {
                ItemsSource = vm.MetricIds.Append(r.Metric).Distinct().ToArray(),
                SelectedItem = r.Metric,
            };
            metric.SelectionChanged += (_, _) =>
            {
                if (metric.SelectedItem is string selection) { r.Metric = selection; UpdateSummary(); }
            };
            var state = new ComboBox { ItemsSource = Enum.GetValues<PetState>(), SelectedItem = r.State };
            state.SelectionChanged += (_, _) =>
            {
                if (state.SelectedItem is PetState selection) { r.State = selection; UpdateSummary(); }
            };
            p.Children.Add(Caption(L("数据源", "Metric")));
            p.Children.Add(metric);
            p.Children.Add(Caption(L("触发动作", "Pet action")));
            p.Children.Add(state);
            Toggle(p, L("启用此规则", "Rule enabled"), r.Enabled, v => r.Enabled = v);
            Toggle(p, L("低于阈值时触发", "Trigger below threshold"), r.Below, v => { r.Below = v; UpdateSummary(); });
            Number(p, L("触发阈值", "Threshold"), r.Threshold, 0, 100, v => { r.Threshold = v; UpdateSummary(); });
            Number(p, L("持续秒数", "Sustained duration (s)"), r.DurationSeconds, 0, 3600, v => r.DurationSeconds = (int)v);
            Number(p, L("优先级", "Priority"), r.Priority, 0, 100, v => r.Priority = (int)v);
            p.Children.Add(StyledButton(L("移除规则", "Remove rule"), () =>
            {
                vm.RemoveRule(r);
                ShowPage("Rules");
            }));
            cards.Add(Card(p));
        }

        return ColumnsWithLimit(2, cards.ToArray());
    }

    Control About()
    {
        var assembly = typeof(SettingsWindow).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version?.ToString(3);

        var overview = Section(
            "DesktopPet Monitor",
            L("跨平台透明桌宠、实时系统监控与 AI 额度仪表盘", "Cross-platform transparent desktop companion, telemetry & AI quota dashboard"));

        var badges = Row(
            UiTheme.Badge($"v{version}", Palette.AccentBright, Palette.AccentSoftBg),
            UiTheme.Badge(".NET 10", Palette.TextPrimary, Palette.ElevatedBg),
            UiTheme.Badge("Avalonia 12", Palette.TextPrimary, Palette.ElevatedBg),
            UiTheme.Badge("MIT License", Palette.Success, Palette.SuccessSoftBg));
        overview.Children.Add(badges);

        overview.Children.Add(Caption(L(
            "所有监控数据与 PNG 角色资源均在本地独立保存，不会上传任何用户图片或额度凭据。",
            "All telemetry and PNG character resources stay local. Private images and credentials are never uploaded.")));
        overview.Children.Add(Caption(L(
            "从 GitHub Releases 手动下载更新。应用未签名，macOS 专属桌面行为待验证。",
            "Download updates manually from GitHub Releases. Builds are unsigned; macOS desktop-specific behavior awaits verification.")));

        var storage = Section(
            L("数据与更新", "Storage & updates"),
            L("配置、日志与导入的角色副本存放于以下目录", "Settings, logs, and imported character copies are stored here"));
        CopyPath(storage, vm.Store.Root, L("数据目录", "Data directory"));
        storage.Children.Add(StyledButton(
            L("打开 GitHub Releases", "Open GitHub Releases"),
            () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/MagicGunner/desktop-pet-monitor/releases") { UseShellExecute = true }),
            styleClass: "primary",
            stretch: false));

        return ColumnsWithLimit(2, Card(overview), Card(storage));
    }
}
