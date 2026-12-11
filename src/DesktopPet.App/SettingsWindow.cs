using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Infrastructure;
namespace DesktopPet.App;
public sealed partial class SettingsWindow : Window
{
 readonly MonitorViewModel vm;readonly PetWindow pet;
 readonly TextBlock message=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brush.Parse("#48A99D")};
 public SettingsWindow(MonitorViewModel vm,PetWindow pet){this.vm=vm;this.pet=pet;Title="DesktopPet Monitor · Settings";Width=1120;Height=820;MinWidth=640;MinHeight=500;var size=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--settings-size=",StringComparison.Ordinal))?[16..].Split('x');if(size is {Length:2}&&int.TryParse(size[0],out var width)&&int.TryParse(size[1],out var height)&&width is >=640 and <=3840&&height is >=500 and <=2160){Width=width;Height=height;}BuildShell();Closed+=(_,_)=>{foreach(var close in cleanup)close();cleanup.Clear();};}
 static StackPanel Column()=>new(){Spacing=9};
 static TextBlock Text(string value)=>new(){Text=value,TextWrapping=TextWrapping.Wrap};
 static Button Button(string label,Action action){var b=new Button{Content=Text(label),MinHeight=36,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new(12,8)};b.Click+=(_,_)=>action();return b;}
 static void Check(StackPanel p,string label,bool value,Action<bool> set){var c=new CheckBox{Content=Text(label),IsChecked=value};c.IsCheckedChanged+=(_,_)=>set(c.IsChecked==true);p.Children.Add(c);}
 static TextBox Input(StackPanel p,string label,string value,Action<string> set){var field=Column();field.Spacing=5;field.Children.Add(Text(label));var t=new TextBox{Text=value,MinHeight=34};t.TextChanged+=(_,_)=>set(t.Text??"");field.Children.Add(t);p.Children.Add(field);return t;}
 static void Number(StackPanel p,string label,double value,double min,double max,Action<double> set){var field=new Grid{ColumnDefinitions=new("*,128"),ColumnSpacing=10};var text=Text(label);text.VerticalAlignment=VerticalAlignment.Center;field.Children.Add(text);var n=new NumericUpDown{Value=(decimal)value,Minimum=(decimal)min,Maximum=(decimal)max,Increment=1,MinHeight=34};n.ValueChanged+=(_,_)=>{if(n.Value is decimal v)set((double)v);};Grid.SetColumn(n,1);field.Children.Add(n);p.Children.Add(field);}
 async void Save(){try{if(vm.PetEditor.IsBusy){message.Text=L("请等待当前资源操作完成","Wait for the current resource operation");return;}if(currentPage=="Pets"&&vm.PetEditor.CanEdit){await vm.PetEditor.SaveAsync();if(!vm.PetEditor.LastOperationSucceeded){message.Text=vm.PetEditor.Status;return;}}vm.Save();pet.Apply();message.Text=L("已保存","Saved");}catch(Exception e){message.Text=L("保存失败","Save failed")+": "+e.Message;}}
 StackPanel Section(string title){var p=Column();p.Children.Add(new TextBlock{Text=title,FontSize=18,FontWeight=FontWeight.SemiBold,Margin=new(0,0,0,7)});return p;}
 Control General(){var s=vm.Settings;var appearance=Section(L("外观","Appearance"));var interaction=Section(L("交互","Interaction"));var performance=Section(L("性能与动画","Performance & animation"));var startup=Section(L("启动与语言","Startup & language"));var panel=Section(L("监控面板","Monitor panel"));
 Check(appearance,L("浅色主题","Light theme"),s.LightTheme,v=>{s.LightTheme=v;pet.Apply();BuildShell();});Check(appearance,L("紧凑面板","Compact panel"),s.CompactMode,v=>s.CompactMode=v);Number(appearance,L("缩放 %","Scale %"),s.Scale*100,25,300,v=>s.Scale=v/100);Number(appearance,L("透明度 %","Opacity %"),s.Opacity*100,20,100,v=>s.Opacity=v/100);
 Check(interaction,L("始终置顶","Always on top"),s.Topmost,v=>s.Topmost=v);Check(interaction,L("锁定位置","Lock position"),s.Locked,v=>s.Locked=v);Check(interaction,L("鼠标穿透 · 托盘恢复","Click through · restore via tray"),s.ClickThrough,v=>{s.ClickThrough=v;if(v){s.PanelOnHover=false;BuildShell();}});Number(interaction,L("休眠等待秒数","Sleep after seconds"),s.SleepAfterSeconds,10,86400,v=>s.SleepAfterSeconds=(int)v);
 Number(performance,L("动画速度 %","Animation speed %"),s.Speed*100,10,400,v=>s.Speed=v/100);Number(performance,L("渲染刷新上限 FPS","Render refresh FPS"),s.Fps,1,60,v=>s.Fps=(int)v);Number(performance,L("系统采样秒数","Sampling seconds"),s.SampleSeconds,1,60,v=>s.SampleSeconds=(int)v);performance.Children.Add(new TextBlock{Text=L("动作帧率请在角色页面单独配置。","Configure action FPS separately on the Pets page."),Foreground=Muted,TextWrapping=TextWrapping.Wrap});
 var language=new ComboBox{ItemsSource=new[]{"中文 / English","English"},SelectedIndex=s.Language=="en"?1:0,HorizontalAlignment=HorizontalAlignment.Stretch};language.SelectionChanged+=(_,_)=>{s.Language=language.SelectedIndex==1?"en":"zh";BuildShell();};startup.Children.Add(language);startup.Children.Add(Row(Button(L("启用开机启动","Enable startup"),()=>Startup(true)),Button(L("关闭开机启动","Disable startup"),()=>Startup(false))));startup.Children.Add(Text(L("关闭设置不会退出桌宠。macOS 专属桌面行为待验证。","Closing settings keeps your pet running. macOS desktop-specific behavior is pending verification.")));Check(panel,L("启用面板","Enable panel"),s.PanelVisible,v=>s.PanelVisible=v);
 Check(panel,L("悬停时显示","Show on hover"),s.PanelOnHover,v=>{s.PanelOnHover=v;if(v&&s.ClickThrough){s.ClickThrough=false;BuildShell();}});
 Check(panel,L("固定面板","Pin panel"),s.PanelPinned,v=>s.PanelPinned=v);
 Check(panel,L("优先在左侧显示","Prefer left side"),s.PanelLeft,v=>s.PanelLeft=v);
 Number(panel,L("隐藏延迟（毫秒）","Hide delay (ms)"),s.PanelHideMilliseconds,100,5000,v=>s.PanelHideMilliseconds=(int)v);
 Number(panel,L("面板宽度","Panel width"),s.PanelWidth,240,380,v=>s.PanelWidth=(int)v);
 Check(panel,L("后台定期查询 AI","Poll AI in background"),s.RefreshAiInBackground,v=>s.RefreshAiInBackground=v);
 return ColumnsWithLimit(2,Card(appearance),Card(interaction),Card(panel),Card(performance),Card(startup));}
 void Startup(bool enabled){try{StartupService.Set(enabled);message.Text=L("开机启动已更新","Startup updated");}catch(Exception e){message.Text=e.Message;}}
 Control Rules()
 {
     var general=Section(L("联动与提醒","Rules & notifications"));
     Check(general,L("启用联动","Enable rules"),vm.Settings.RulesEnabled,v=>vm.Settings.RulesEnabled=v);
     Check(general,L("启用提示","Notifications"),vm.Settings.Notifications,v=>vm.Settings.Notifications=v);
     Check(general,L("提醒音","Sound"),vm.Settings.Sound,v=>vm.Settings.Sound=v);
     Number(general,L("安静开始小时","Quiet start hour"),vm.Settings.QuietStart,0,23,v=>vm.Settings.QuietStart=(int)v);
     Number(general,L("安静结束小时","Quiet end hour"),vm.Settings.QuietEnd,0,23,v=>vm.Settings.QuietEnd=(int)v);
     general.Children.Add(Button(L("添加内存用量规则","Add memory rule"),()=>{
         vm.Settings.Rules.Add(new(){Metric="memory",Threshold=85,State=DesktopPet.Core.PetState.Warning});
         ShowPage("Rules");
     }));
     var cards=new List<Control>{Card(general)};
     foreach(var rule in vm.Settings.Rules)
     {
         var p=Section(L("监控规则","Monitoring rule"));
         var metric=new ComboBox{ItemsSource=vm.MetricIds.Append(rule.Metric).Distinct().ToArray(),SelectedItem=rule.Metric};
         metric.SelectionChanged+=(_,_)=>{if(metric.SelectedItem is string selected)rule.Metric=selected;};
         p.Children.Add(metric);
         var state=new ComboBox{ItemsSource=Enum.GetValues<DesktopPet.Core.PetState>(),SelectedItem=rule.State};
         state.SelectionChanged+=(_,_)=>{if(state.SelectedItem is DesktopPet.Core.PetState selected)rule.State=selected;};
         p.Children.Add(state);
         Check(p,L("启用","Enabled"),rule.Enabled,v=>rule.Enabled=v);
         Check(p,L("低于阈值时触发","Trigger below threshold"),rule.Below,v=>rule.Below=v);
         Number(p,L("阈值","Threshold"),rule.Threshold,0,100,v=>rule.Threshold=v);
         Number(p,L("持续秒数","Duration seconds"),rule.DurationSeconds,0,3600,v=>rule.DurationSeconds=(int)v);
         Number(p,L("优先级","Priority"),rule.Priority,0,100,v=>rule.Priority=(int)v);
         p.Children.Add(Button(L("移除规则","Remove rule"),()=>{
             vm.RemoveRule(rule);
             ShowPage("Rules");
         }));
         cards.Add(Card(p));
     }
     return ColumnsWithLimit(2,cards.ToArray());
 }
 Control About(){var p=Section("DesktopPet Monitor");p.Children.Add(Text(typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3)??"Development"));p.Children.Add(Text(".NET 10 · Avalonia · MIT"));p.Children.Add(Text(L("监控数据在本机处理，用户资源独立保存。","Monitoring stays local; custom resources are stored separately.")));p.Children.Add(Text(L("从 GitHub Releases 手动下载更新。应用未签名，macOS 桌面专属行为待验证。","Download updates from GitHub Releases. The application is unsigned; macOS desktop-specific behavior awaits verification.")));CopyPath(p,vm.Store.Root);p.Children.Add(Button(L("查看更新","Check releases"),()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/MagicGunner/desktop-pet-monitor/releases"){UseShellExecute=true})));return p;}
}


