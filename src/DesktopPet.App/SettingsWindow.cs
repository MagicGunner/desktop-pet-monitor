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
public sealed partial class SettingsWindow : Window
{
    sealed record PetChoice(string Directory,string Name){public override string ToString()=>Name;}
    readonly MonitorViewModel vm;readonly PetWindow pet;
    readonly TextBlock message=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brush.Parse("#7BD3CF")};
    public SettingsWindow(MonitorViewModel vm,PetWindow pet)
    {
        this.vm=vm;this.pet=pet;Title="DesktopPet Monitor · Settings";Width=860;Height=700;MinWidth=720;MinHeight=560;
        Width=1120;Height=820;MinWidth=640;MinHeight=500;BuildShell();Closed+=(_,_)=>{foreach(var close in cleanup)close();cleanup.Clear();};
    }
    static StackPanel Column()=>new(){Spacing=12};
    static TextBlock Text(string value)=>new(){Text=value,TextWrapping=TextWrapping.Wrap};
    static void Check(StackPanel p,string name,bool value,Action<bool> set){var c=new CheckBox{Content=name,IsChecked=value};c.IsCheckedChanged+=(_,_)=>set(c.IsChecked==true);p.Children.Add(c);}
    static TextBox Input(StackPanel p,string name,string value,Action<string> set){p.Children.Add(Text(name));var t=new TextBox{Text=value};t.TextChanged+=(_,_)=>set(t.Text??"");p.Children.Add(t);return t;}
    static void Number(StackPanel p,string name,double value,double min,double max,Action<double> set){p.Children.Add(Text(name));var n=new NumericUpDown{Value=(decimal)value,Minimum=(decimal)min,Maximum=(decimal)max,Increment=1};n.ValueChanged+=(_,_)=>{if(n.Value is decimal v)set((double)v);};p.Children.Add(n);}
    void Save(){try{vm.Save();pet.Apply();message.Text="已保存 / Saved";}catch(Exception e){message.Text="保存失败 / Save failed: "+e.Message;}}
    Control General()
    {
        var p=Column();var s=vm.Settings; var language=new ComboBox{ItemsSource=new[]{"中文 / English","English"},SelectedIndex=s.Language=="en"?1:0};language.SelectionChanged+=(_,_)=>{s.Language=language.SelectedIndex==1?"en":"zh";BuildShell();};p.Children.Add(language); Check(p,L("紧凑模式","Compact mode"),s.CompactMode,v=>s.CompactMode=v);Number(p,L("休眠等待秒数","Sleep after seconds"),s.SleepAfterSeconds,10,86400,v=>s.SleepAfterSeconds=(int)v);
        Check(p,"置顶 / Always on top",s.Topmost,v=>s.Topmost=v);Check(p,"锁定位置 / Lock position",s.Locked,v=>s.Locked=v);
        Check(p,"鼠标穿透（托盘可恢复）/ Click through",s.ClickThrough,v=>s.ClickThrough=v);
        Check(p,"浅色主题 / Light theme",s.LightTheme,v=>{s.LightTheme=v;pet.Apply();BuildShell();});
        Number(p,"缩放百分比 / Scale %",s.Scale*100,25,300,v=>s.Scale=v/100);Number(p,"透明度 / Opacity %",s.Opacity*100,20,100,v=>s.Opacity=v/100);
        Number(p,"动画速度 / Speed %",s.Speed*100,10,400,v=>s.Speed=v/100);Number(p,"渲染刷新上限 / Render refresh FPS",s.Fps,1,60,v=>s.Fps=(int)v);
        Number(p,"系统采样间隔（秒）/ Sampling seconds",s.SampleSeconds,1,60,v=>s.SampleSeconds=(int)v);
        p.Children.Add(Text("界面采用中英双语。关闭设置窗口不会退出桌宠。\nmacOS Space / 全屏行为待实机验收。"));
        p.Children.Add(PetWindow.Button("启用开机启动 / Enable startup",()=>Startup(true)));p.Children.Add(PetWindow.Button("关闭开机启动 / Disable startup",()=>Startup(false)));return p;
    }
    void Startup(bool enabled){try{StartupService.Set(enabled);message.Text="开机启动已更新 / Startup updated";}catch(Exception e){message.Text=e.Message;}}
    Control Rules()
    {
        var p=Column();Check(p,"启用联动 / Enable rules",vm.Settings.RulesEnabled,v=>vm.Settings.RulesEnabled=v);Check(p,"启用提示 / Notifications",vm.Settings.Notifications,v=>vm.Settings.Notifications=v);Check(p,"提醒音 / Sound",vm.Settings.Sound,v=>vm.Settings.Sound=v);
        Number(p,"安静时段开始（小时）/ Quiet start",vm.Settings.QuietStart,0,23,v=>vm.Settings.QuietStart=(int)v);Number(p,"安静时段结束 / Quiet end",vm.Settings.QuietEnd,0,23,v=>vm.Settings.QuietEnd=(int)v);
        foreach(var rule in vm.Settings.Rules){p.Children.Add(Text(rule.Metric+" → "+rule.State));Check(p,"启用 / Enabled",rule.Enabled,v=>rule.Enabled=v);Number(p,"阈值 / Threshold",rule.Threshold,0,100,v=>rule.Threshold=v);Number(p,"持续秒数 / Duration",rule.DurationSeconds,0,3600,v=>rule.DurationSeconds=(int)v);Number(p,"优先级 / Priority",rule.Priority,0,100,v=>rule.Priority=(int)v);}
        p.Children.Add(Text("规则持续满足只提醒一次；恢复后可重新提醒。任务生命周期未有可靠来源时不触发 AI 任务事件。"));return p;
    }
    Control About(){var p=Column();p.Children.Add(Text("DesktopPet Monitor · 0.1.0\n.NET 10 · Avalonia · MIT\n本机处理监控数据，用户资源不会随升级覆盖。\n更新方式：从项目 GitHub Releases 手动下载。\n未签名 / Unsigned\n配置目录："+vm.Store.Root));CopyPath(p,vm.Store.Root);p.Children.Add(PetWindow.Button("查看更新 / Check releases",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/MagicGunner/desktop-pet-monitor/releases"){UseShellExecute=true})));return p;}
}



