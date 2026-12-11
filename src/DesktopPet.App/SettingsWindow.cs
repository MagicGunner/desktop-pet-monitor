using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using System.Text.Json;

namespace DesktopPet.App;
public sealed class SettingsWindow : Window
{
    sealed record PetChoice(string Directory,string Name){public override string ToString()=>Name;}
    readonly MonitorViewModel vm;readonly PetWindow pet;
    readonly TextBlock message=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brush.Parse("#7BD3CF")};
    public SettingsWindow(MonitorViewModel vm,PetWindow pet)
    {
        this.vm=vm;this.pet=pet;Title="DesktopPet Monitor · Settings";Width=860;Height=700;MinWidth=720;MinHeight=560;
        Background=Brush.Parse(vm.Settings.LightTheme?"#F5F7FA":"#151B28");
        var root=new DockPanel{Margin=new Thickness(24)};
        var header=new StackPanel{Spacing=6,Margin=new Thickness(0,0,0,20)};
        header.Children.Add(new TextBlock{Text="DesktopPet Monitor",FontSize=28,FontWeight=FontWeight.Bold});header.Children.Add(new TextBlock{Text="你的桌面伙伴 · Your desktop companion",Foreground=Brushes.Gray});DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var footer=new StackPanel{Spacing=8,Margin=new Thickness(0,12,0,0)};footer.Children.Add(message);footer.Children.Add(PetWindow.Button("保存全部 / Save all",Save));DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var tabs=new TabControl();
        void Tab(string name,Control content)=>tabs.Items.Add(new TabItem{Header=name,FontSize=14,Content=new ScrollViewer{Content=content,Margin=new Thickness(0,16,0,0)}});
        Tab("通用 / General",General());Tab("角色 / Pets",Pets());Tab("面板 / Widgets",Widgets());Tab("AI",Ai());Tab("规则 / Rules",Rules());Tab("关于 / About",About());root.Children.Add(tabs);Content=root;
    }
    static StackPanel Column()=>new(){Spacing=12};
    static TextBlock Text(string value)=>new(){Text=value,TextWrapping=TextWrapping.Wrap};
    static void Check(StackPanel p,string name,bool value,Action<bool> set){var c=new CheckBox{Content=name,IsChecked=value};c.IsCheckedChanged+=(_,_)=>set(c.IsChecked==true);p.Children.Add(c);}
    static TextBox Input(StackPanel p,string name,string value,Action<string> set){p.Children.Add(Text(name));var t=new TextBox{Text=value};t.TextChanged+=(_,_)=>set(t.Text??"");p.Children.Add(t);return t;}
    static void Number(StackPanel p,string name,double value,double min,double max,Action<double> set){p.Children.Add(Text(name));var n=new NumericUpDown{Value=(decimal)value,Minimum=(decimal)min,Maximum=(decimal)max,Increment=1};n.ValueChanged+=(_,_)=>{if(n.Value is decimal v)set((double)v);};p.Children.Add(n);}
    void Save(){try{vm.Save();pet.Apply();message.Text="已保存 / Saved";}catch(Exception e){message.Text="保存失败 / Save failed: "+e.Message;}}
    Control General()
    {
        var p=Column();var s=vm.Settings;
        Check(p,"置顶 / Always on top",s.Topmost,v=>s.Topmost=v);Check(p,"锁定位置 / Lock position",s.Locked,v=>s.Locked=v);
        Check(p,"鼠标穿透（托盘可恢复）/ Click through",s.ClickThrough,v=>s.ClickThrough=v);
        Check(p,"浅色主题 / Light theme",s.LightTheme,v=>s.LightTheme=v);
        Number(p,"缩放百分比 / Scale %",s.Scale*100,25,300,v=>s.Scale=v/100);Number(p,"透明度 / Opacity %",s.Opacity*100,20,100,v=>s.Opacity=v/100);
        Number(p,"动画速度 / Speed %",s.Speed*100,10,400,v=>s.Speed=v/100);Number(p,"动画 FPS（15 / 30 / 60）",s.Fps,1,60,v=>s.Fps=(int)v);
        Number(p,"系统采样间隔（秒）/ Sampling seconds",s.SampleSeconds,1,60,v=>s.SampleSeconds=(int)v);
        p.Children.Add(Text("界面采用中英双语。关闭设置窗口不会退出桌宠。\nmacOS Space / 全屏行为待实机验收。"));
        p.Children.Add(PetWindow.Button("启用开机启动 / Enable startup",()=>Startup(true)));p.Children.Add(PetWindow.Button("关闭开机启动 / Disable startup",()=>Startup(false)));return p;
    }
    void Startup(bool enabled){try{StartupService.Set(enabled);message.Text="开机启动已更新 / Startup updated";}catch(Exception e){message.Text=e.Message;}}
    Control Pets()
    {
        var p=Column();p.Children.Add(Text("导入包含 PNG 或动作子文件夹的目录；支持 pet.json 多动作清单。用户资源独立保存。GIF / WebP 动画暂不支持，请导出 PNG 序列。"));
        var list=new ComboBox{HorizontalAlignment=HorizontalAlignment.Stretch};
        void Reload(){var choices=new[]{Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit")}.Concat(vm.Library.List()).Select(d=>{try{return new PetChoice(d,PetLibrary.Read(d).Name);}catch{return new PetChoice(d,"缺失 / Unavailable");}}).ToArray();list.ItemsSource=choices;list.SelectedItem=choices.FirstOrDefault(c=>c.Directory==vm.Settings.PetDirectory)??choices.First();}
        Reload();p.Children.Add(list);
        p.Children.Add(PetWindow.Button("切换角色 / Select pet",()=>{if(list.SelectedItem is PetChoice choice){vm.Settings.PetDirectory=choice.Directory;pet.ReloadPet();Save();}}));
        var import=PetWindow.Button("导入文件夹 / Import folder",()=>{});import.Click+=async(_,_)=>{
            var dirs=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{Title="选择角色文件夹 / Select pet folder",AllowMultiple=false});
            if(dirs.Count==0)return;
            try{var path=dirs[0].TryGetLocalPath()??throw new IOException("Local folder required");var imported=await Task.Run(()=>vm.Library.Import(path));vm.Settings.PetDirectory=imported;pet.ReloadPet();Reload();Save();}catch(Exception e){message.Text="导入失败 / Import failed: "+e.Message;}
        };p.Children.Add(import);
        p.Children.Add(PetWindow.Button("删除选中的导入角色 / Delete imported pet",()=>{try{if(list.SelectedItem is PetChoice choice){vm.Library.Remove(choice.Directory);if(vm.Settings.PetDirectory==choice.Directory)vm.Settings.PetDirectory="";pet.ReloadPet();Reload();Save();}}catch(Exception e){message.Text=e.Message;}}));
        var actions=new ComboBox{ItemsSource=Enum.GetNames<PetState>(),SelectedIndex=0};p.Children.Add(actions);p.Children.Add(PetWindow.Button("预览动作 / Preview action",()=>{if(actions.SelectedItem is string s)pet.SetState(Enum.Parse<PetState>(s));}));return p;
    }
    Control Widgets()
    {
        var p=Column();Check(p,"显示面板 / Show panel",vm.Settings.PanelVisible,v=>vm.Settings.PanelVisible=v);Check(p,"面板位于左侧 / Panel on left",vm.Settings.PanelLeft,v=>vm.Settings.PanelLeft=v);
        var list=new ListBox{Height=135};p.Children.Add(list);var editor=Column();
        void Reload(){var selected=list.SelectedIndex;list.ItemsSource=vm.Settings.Widgets.ToArray();list.SelectedIndex=Math.Clamp(selected,0,Math.Max(0,vm.Settings.Widgets.Count-1));}
        list.SelectionChanged+=(_,_)=>{
            editor.Children.Clear();if(list.SelectedItem is not WidgetConfig w)return;
            Input(editor,"显示名称 / Label",w.Name,v=>w.Name=v);
            editor.Children.Add(Text("指标 / Metric"));var metric=new ComboBox{ItemsSource=vm.MetricIds,SelectedItem=w.Metric};metric.SelectionChanged+=(_,_)=>{if(metric.SelectedItem is string m)w.Metric=m;};editor.Children.Add(metric);
            var kind=new ComboBox{ItemsSource=Enum.GetValues<WidgetKind>(),SelectedItem=w.Kind};kind.SelectionChanged+=(_,_)=>{if(kind.SelectedItem is WidgetKind k)w.Kind=k;};editor.Children.Add(kind);
            Check(editor,"启用 / Enabled",w.Enabled,v=>w.Enabled=v);Number(editor,"字体大小 / Font size",w.FontSize,10,48,v=>w.FontSize=v);Number(editor,"宽度 / Width",w.Width,120,600,v=>w.Width=v);
            Input(editor,"颜色 / Color #RRGGBB",w.Color,v=>w.Color=v);Input(editor,"数值格式 / Format (0.0)",w.Format,v=>w.Format=v);Number(editor,"显示刷新间隔 / Refresh seconds",w.RefreshSeconds,1,3600,v=>w.RefreshSeconds=(int)v);
        };
        var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
        row.Children.Add(PetWindow.Button("＋ 添加 / Add",()=>{vm.Settings.Widgets.Add(new());Reload();list.SelectedIndex=vm.Settings.Widgets.Count-1;}));
        row.Children.Add(PetWindow.Button("删除 / Remove",()=>{if(list.SelectedItem is WidgetConfig w)vm.Settings.Widgets.Remove(w);Reload();}));
        void Move(int delta){var i=list.SelectedIndex;var j=i+delta;if(i<0||j<0||j>=vm.Settings.Widgets.Count)return;var w=vm.Settings.Widgets[i];vm.Settings.Widgets.RemoveAt(i);vm.Settings.Widgets.Insert(j,w);Reload();list.SelectedIndex=j;}
        row.Children.Add(PetWindow.Button("↑",()=>Move(-1)));row.Children.Add(PetWindow.Button("↓",()=>Move(1)));p.Children.Add(row);
        int drag=-1;double startY=0;
        list.AddHandler(InputElement.PointerPressedEvent,(_,e)=>{drag=list.SelectedIndex;startY=e.GetPosition(list).Y;},Avalonia.Interactivity.RoutingStrategies.Bubble,true);
        list.AddHandler(InputElement.PointerReleasedEvent,(_,e)=>{if(drag>=0&&Math.Abs(e.GetPosition(list).Y-startY)>12){list.SelectedIndex=drag;Move(e.GetPosition(list).Y>startY?1:-1);}drag=-1;},Avalonia.Interactivity.RoutingStrategies.Bubble,true);
        p.Children.Add(Text("拖动一行可上下排序，也可用 ↑ / ↓。 / Drag a row to reorder."));p.Children.Add(editor);Reload();
        var name=new TextBox{PlaceholderText="布局名称 / Preset name"};p.Children.Add(name);var presets=new ComboBox{ItemsSource=vm.Settings.Presets.Keys.ToArray()};p.Children.Add(presets);
        List<WidgetConfig> Clone(List<WidgetConfig> items)=>JsonSerializer.Deserialize<List<WidgetConfig>>(JsonSerializer.Serialize(items))!;
        p.Children.Add(PetWindow.Button("保存布局 / Save preset",()=>{if(!string.IsNullOrWhiteSpace(name.Text)){vm.Settings.Presets[name.Text]=Clone(vm.Settings.Widgets);presets.ItemsSource=vm.Settings.Presets.Keys.ToArray();Save();}}));
        p.Children.Add(PetWindow.Button("载入布局 / Load preset",()=>{if(presets.SelectedItem is string key){vm.Settings.Widgets=Clone(vm.Settings.Presets[key]);Reload();Save();}}));
        p.Children.Add(PetWindow.Button("恢复默认 / Reset layout",()=>{vm.Settings.Widgets=AppSettings.Defaults();Reload();Save();}));return p;
    }
    Control Ai()
    {
        var p=Column();Check(p,"启用 Codex 额度查询 / Enable Codex",vm.Settings.CodexEnabled,v=>vm.Settings.CodexEnabled=v);Input(p,"Codex 可执行文件路径 / Executable",vm.Settings.CodexPath,v=>vm.Settings.CodexPath=v);
        Number(p,"查询间隔（秒）/ Poll seconds",vm.Settings.AiSeconds,30,3600,v=>vm.Settings.AiSeconds=(int)v);
        Check(p,"启用 Antigravity / Enable Antigravity",vm.Settings.AntigravityEnabled,v=>vm.Settings.AntigravityEnabled=v);Input(p,"Antigravity agy 可执行文件路径 / Executable",vm.Settings.AntigravityPath,v=>vm.Settings.AntigravityPath=v);
        var info=Text(vm.AiStatus);p.Children.Add(info);
        var refresh=PetWindow.Button("立即刷新 / Refresh now",()=>{});refresh.Click+=async(_,_)=>{refresh.IsEnabled=false;try{await vm.RefreshAi();info.Text="Codex: "+vm.AiStatus+"\nAntigravity: "+vm.AntigravityStatus;}catch(Exception e){info.Text=e.Message;}finally{refresh.IsEnabled=true;}};p.Children.Add(refresh);
        p.Children.Add(Text("Codex: account/rateLimits/read。Antigravity: agy usage --json（1.5.22+）。使用官方 CLI 现有登录，不读取网页 Cookie、不发起模型任务。Token 消耗不等于套餐剩余额度。\nOfficial read-only quota commands; no model turns. 外部 AI 任务生命周期未接入，不模拟任务完成。刷新后重新打开面板编辑页可选择返回的全部模型组。"));return p;
    }
    Control Rules()
    {
        var p=Column();Check(p,"启用联动 / Enable rules",vm.Settings.RulesEnabled,v=>vm.Settings.RulesEnabled=v);Check(p,"启用提示 / Notifications",vm.Settings.Notifications,v=>vm.Settings.Notifications=v);Check(p,"提醒音 / Sound",vm.Settings.Sound,v=>vm.Settings.Sound=v);
        Number(p,"安静时段开始（小时）/ Quiet start",vm.Settings.QuietStart,0,23,v=>vm.Settings.QuietStart=(int)v);Number(p,"安静时段结束 / Quiet end",vm.Settings.QuietEnd,0,23,v=>vm.Settings.QuietEnd=(int)v);
        foreach(var rule in vm.Settings.Rules){p.Children.Add(Text(rule.Metric+" → "+rule.State));Check(p,"启用 / Enabled",rule.Enabled,v=>rule.Enabled=v);Number(p,"阈值 / Threshold",rule.Threshold,0,100,v=>rule.Threshold=v);Number(p,"持续秒数 / Duration",rule.DurationSeconds,0,3600,v=>rule.DurationSeconds=(int)v);Number(p,"优先级 / Priority",rule.Priority,0,100,v=>rule.Priority=(int)v);}
        p.Children.Add(Text("规则持续满足只提醒一次；恢复后可重新提醒。任务生命周期未有可靠来源时不触发 AI 任务事件。"));return p;
    }
    Control About(){var p=Column();p.Children.Add(Text("DesktopPet Monitor · 0.1.0\n.NET 10 · Avalonia · MIT\n本机处理监控数据，用户资源不会随升级覆盖。\n更新方式：从项目 GitHub Releases 手动下载。\n未签名 / Unsigned\n配置目录："+vm.Store.Root));p.Children.Add(PetWindow.Button("查看更新 / Check releases",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/MagicGunner/desktop-pet-monitor/releases"){UseShellExecute=true})));return p;}
}

