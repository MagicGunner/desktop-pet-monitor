using Avalonia.Platform.Storage;
using Avalonia.Input.Platform;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DesktopPet.Core;
using System.Text.Json;
namespace DesktopPet.App;
public sealed partial class SettingsWindow
{
 string MetricText(WidgetConfig w){vm.Metrics.TryGetValue(w.Metric,out var v);if(w.Kind==WidgetKind.Countdown)return v?.ResetAt is {} t?(t-DateTimeOffset.Now>TimeSpan.Zero?(t-DateTimeOffset.Now).ToString(@"d\.hh\:mm\:ss"):L("等待刷新","Refresh pending")):"—";if(v?.Value is not double n)return v?.Status??L("暂无数据","Unavailable");try{return n.ToString(w.Format)+" "+v.Unit;}catch{return n.ToString("0.0")+" "+v.Unit;}}
 Control Widgets(){var left=Column();var middle=Column();var right=Column();var root=Column();var available=new ComboBox{ItemsSource=vm.MetricIds,SelectedIndex=0,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch};var labels=new Dictionary<string,TextBlock>();var list=new ListBox{Height=160,ItemTemplate=new Avalonia.Controls.Templates.FuncDataTemplate<WidgetConfig>((w,_)=>{var label=new TextBlock{Text=w?.ToString(),TextWrapping=TextWrapping.Wrap};if(w is not null)labels[w.Id]=label;return label;})};ScrollViewer.SetHorizontalScrollBarVisibility(list,Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);var live=Column();var gaugePreviews=new Dictionary<string,QuotaGaugeView>();left.Children.Add(Text(L("可用监控项","Available metrics")));left.Children.Add(available);left.Children.Add(Button(L("添加到面板","Add widget"),()=>{if(available.SelectedItem is string id){vm.Settings.Widgets.Add(new(){Metric=id,Name=id,Kind=id.EndsWith(".quota",StringComparison.Ordinal)?WidgetKind.QuotaRing:WidgetKind.Percent});Reload(vm.Settings.Widgets.Count-1);}}));left.Children.Add(list);
 void Reload(int index=0){list.ItemsSource=vm.Settings.Widgets.ToArray();list.SelectedIndex=Math.Clamp(index,0,Math.Max(0,vm.Settings.Widgets.Count-1));Render();}
 void Move(int delta){int i=list.SelectedIndex,j=i+delta;if(i<0||j<0||j>=vm.Settings.Widgets.Count)return;var w=vm.Settings.Widgets[i];vm.Settings.Widgets.RemoveAt(i);vm.Settings.Widgets.Insert(j,w);Reload(j);}
 left.Children.Add(Row(Button("↑",()=>Move(-1)),Button("↓",()=>Move(1)),Button(L("移除","Remove"),()=>{if(list.SelectedItem is WidgetConfig w)vm.Settings.Widgets.Remove(w);Reload();})));
 int drag=-1;double start=0;list.AddHandler(InputElement.PointerPressedEvent,(_,e)=>{drag=list.SelectedIndex;start=e.GetPosition(list).Y;},Avalonia.Interactivity.RoutingStrategies.Bubble,true);list.AddHandler(InputElement.PointerReleasedEvent,(_,e)=>{if(drag>=0&&Math.Abs(e.GetPosition(list).Y-start)>12){list.SelectedIndex=drag;Move(e.GetPosition(list).Y>start?1:-1);}drag=-1;},Avalonia.Interactivity.RoutingStrategies.Bubble,true);
 left.Children.Add(Text(L("拖动行或使用箭头排序","Drag rows or use arrow buttons")));Check(left,L("显示面板","Show panel"),vm.Settings.PanelVisible,v=>vm.Settings.PanelVisible=v);Check(left,L("面板靠左","Panel on left"),vm.Settings.PanelLeft,v=>vm.Settings.PanelLeft=v);
 list.SelectionChanged+=(_,_)=>{right.Children.Clear();right.Children.Add(Text(L("组件属性","Widget properties")));if(list.SelectedItem is not WidgetConfig w)return;var source=new ComboBox{ItemsSource=vm.MetricIds,SelectedItem=w.Metric,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch};source.SelectionChanged+=(_,_)=>{if(source.SelectedItem is string metric){w.Metric=metric;w.QuotaGroupId=null;if(metric.EndsWith(".quota",StringComparison.Ordinal))w.Kind=WidgetKind.QuotaRing;Render();}};right.Children.Add(Text(L("数据来源","Metric source")));right.Children.Add(source);Input(right,L("显示名称","Label"),w.Name,v=>{w.Name=v;Render();});Check(right,L("显示","Visible"),w.Enabled,v=>{w.Enabled=v;Render();});var kind=new ComboBox{ItemsSource=Enum.GetValues<WidgetKind>(),SelectedItem=w.Kind};kind.SelectionChanged+=(_,_)=>{if(kind.SelectedItem is WidgetKind k){w.Kind=k;Render();if(list.SelectedItem==w)BuildGaugeOptions((StackPanel)right.Children.First(c=>c.Tag is WidgetConfig),w,Render);}};right.Children.Add(kind);var gaugeOptions=Column();gaugeOptions.Tag=w;BuildGaugeOptions(gaugeOptions,w,Render);right.Children.Add(gaugeOptions);Number(right,L("宽度","Width"),w.Width,120,600,v=>{w.Width=v;Render();});Number(right,L("高度","Height"),w.Height,48,300,v=>{w.Height=v;Render();});Number(right,L("字体大小","Font size"),w.FontSize,10,48,v=>{w.FontSize=v;Render();});Input(right,L("颜色","Color"),w.Color,v=>{w.Color=v;Render();});Input(right,L("数据格式","Number format"),w.Format,v=>{w.Format=v;Render();});Number(right,L("刷新秒数","Refresh seconds"),w.RefreshSeconds,1,3600,v=>w.RefreshSeconds=(int)v);};
 void Render(){foreach(var w in vm.Settings.Widgets)if(labels.TryGetValue(w.Id,out var label))label.Text=w.ToString();foreach(var gauge in gaugePreviews.Values)if(gauge.Parent is Panel parent)parent.Children.Remove(gauge);live.Children.Clear();foreach(var w in vm.Settings.Widgets.Where(w=>w.Enabled)){var p=Column();p.Children.Add(new TextBlock{Text=w.Name,Foreground=Muted,TextWrapping=TextWrapping.Wrap});var color=PetWindow.MetricBrush(w.Color,vm.Settings.LightTheme);if(w.Kind==WidgetKind.QuotaRing){if(!gaugePreviews.TryGetValue(w.Id,out var gauge))gaugePreviews[w.Id]=gauge=new();gauge.Update(vm,w,DateTimeOffset.UtcNow);p.Children.Add(gauge);}else p.Children.Add(new TextBlock{Text=MetricText(w),FontSize=w.FontSize,Foreground=color,TextWrapping=TextWrapping.Wrap});if(w.Kind==WidgetKind.Progress&&vm.Metrics.TryGetValue(w.Metric,out var metric)&&metric.Value is double n)p.Children.Add(new ProgressBar{Value=n,Maximum=100,Height=5});if(w.Kind==WidgetKind.Sparkline&&vm.History.TryGetValue(w.Metric,out var history)&&history.Count>1){var values=history.ToArray();var max=Math.Max(1,values.Max());p.Children.Add(new Avalonia.Controls.Shapes.Polyline{Height=40,Width=Math.Min(w.Width,220),Stroke=color,StrokeThickness=2,Points=new Avalonia.Collections.AvaloniaList<Avalonia.Point>(values.Select((v,i)=>new Avalonia.Point(i*Math.Min(w.Width,220)/(values.Length-1),38-v/max*36)))});}p.Children.Add(new TextBlock{Text=$"{w.Width:0} × {w.Height:0} · "+L("适配预览","Fitted preview"),FontSize=10,Foreground=Muted});var card=Card(p);card.Width=Math.Min(w.Width,240);card.HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Left;card.MinHeight=w.Height;live.Children.Add(card);}}
 middle.Children.Add(Text(L("实时面板预览","Live panel preview")));middle.Children.Add(live);vm.Updated+=Render;cleanup.Add(()=>vm.Updated-=Render);root.Children.Add(Columns(Card(left),Card(middle),Card(right)));
 var presetName=new TextBox{PlaceholderText=L("布局名称","Preset name"),Width=220};var presets=new ComboBox{ItemsSource=vm.Settings.Presets.Keys.ToArray(),Width=220};List<WidgetConfig> Clone(List<WidgetConfig> w)=>JsonSerializer.Deserialize<List<WidgetConfig>>(JsonSerializer.Serialize(w))!;
 root.Children.Add(Row(presetName,presets,Button(L("保存布局","Save preset"),()=>{if(!string.IsNullOrWhiteSpace(presetName.Text)){vm.Settings.Presets[presetName.Text]=Clone(vm.Settings.Widgets);presets.ItemsSource=vm.Settings.Presets.Keys.ToArray();Save();}}),Button(L("加载布局","Load preset"),()=>{if(presets.SelectedItem is string key){vm.Settings.Widgets=Clone(vm.Settings.Presets[key]);Reload();}}),Button(L("恢复默认","Reset layout"),()=>{vm.Settings.Widgets=AppSettings.Defaults();Reload();})));Reload();return root;}
 void BuildGaugeOptions(StackPanel options,WidgetConfig widget,Action render)
 {
     options.Children.Clear();
     if(widget.Kind!=WidgetKind.QuotaRing)return;
     var mode=new ComboBox{ItemsSource=Enum.GetValues<QuotaRingMode>(),SelectedItem=widget.RingMode};
     mode.SelectionChanged+=(_,_)=>{if(mode.SelectedItem is QuotaRingMode selected){widget.RingMode=selected;render();}};
     options.Children.Add(Text(L("圆环模式","Ring mode")));
     options.Children.Add(mode);
     var id=widget.Metric.Split('.')[0];
     var groups=vm.QuotaWindows(id,DateTimeOffset.UtcNow)
         .Select(w=>w.GroupId).Distinct().Append(widget.QuotaGroupId).Where(g=>g is not null).Distinct();
     var all=L("所有模型组","All model groups");
     var group=new ComboBox{ItemsSource=groups.Prepend(all).ToArray(),SelectedItem=widget.QuotaGroupId??all};
     group.SelectionChanged+=(_,_)=>{widget.QuotaGroupId=group.SelectedItem as string==all?null:group.SelectedItem as string;render();};
     options.Children.Add(group);
     Check(options,L("剩余百分比","Show remaining percent"),widget.ShowRemainingPercent,v=>{widget.ShowRemainingPercent=v;render();});
     Check(options,L("重置倒计时","Show reset countdown"),widget.ShowResetCountdown,v=>{widget.ShowResetCountdown=v;render();});
     Check(options,L("提供方名称","Show provider name"),widget.ShowProviderName,v=>{widget.ShowProviderName=v;render();});
     Check(options,L("模型组","Show model group"),widget.ShowModelGroup,v=>{widget.ShowModelGroup=v;render();});
     Number(options,L("圆环直径","Gauge size"),widget.GaugeSize,64,220,v=>{widget.GaugeSize=v;render();});
     Number(options,L("圆环线宽","Gauge thickness"),widget.GaugeThickness,3,24,v=>{widget.GaugeThickness=v;render();});
     Number(options,L("告警阈值 (%)","Warning threshold (%)"),widget.WarningThreshold,0,100,v=>{widget.WarningThreshold=v;render();});
 }

 Control Ai()
 {
     var root=Column();
     Number(root,L("查询间隔秒数","Polling interval seconds"),vm.Settings.AiSeconds,30,3600,v=>vm.Settings.AiSeconds=(int)v);
     root.Children.Add(AsyncButton(L("立即刷新","Refresh now"),vm.RefreshAi));
     var providers=new List<Control>();
     var refreshViews=new List<Action>();
     foreach(var id in new[]{"codex","antigravity"})
     {
         var codex=id=="codex";
         var p=Section(codex?"Codex":"Antigravity");
         Check(p,L("启用","Enabled"),vm.IsProviderEnabled(id),v=>{
             if(codex)vm.Settings.CodexEnabled=v;
             else vm.Settings.AntigravityEnabled=v;
             foreach(var refresh in refreshViews)refresh();
         });
         var path=Input(p,L("CLI 路径","CLI executable"),codex?vm.Settings.CodexPath:vm.Settings.AntigravityPath,v=>{
             if(codex)vm.Settings.CodexPath=v;
             else vm.Settings.AntigravityPath=v;
         });
         p.Children.Add(Row(AsyncButton(L("选择文件","Browse"),async()=>{
             var files=await StorageProvider.OpenFilePickerAsync(new(){AllowMultiple=false});
             if(files.FirstOrDefault()?.TryGetLocalPath() is {} file)path.Text=file;
         }),AsyncButton(L("复制","Copy"),async()=>{
             if(Clipboard is {} c)await c.SetTextAsync(path.Text??"");
         })));
         var time=Text("");
         var gauge=new QuotaGaugeView();
         var config=new WidgetConfig{Metric=id+".quota",Width=380};
         p.Children.Add(time);
         p.Children.Add(gauge);
         void Refresh()
         {
             var now=DateTimeOffset.UtcNow;
             var snapshot=vm.IsProviderEnabled(id)?vm.AiSnapshots.GetValueOrDefault(id):null;
             time.Text=snapshot is null?"":L("最近查询","Last query")+" · "+snapshot.UpdatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
             gauge.Update(vm,config,now);
         }
         refreshViews.Add(Refresh);
         providers.Add(Card(p));
     }
     void RefreshAll(){foreach(var refresh in refreshViews)refresh();}
     var tick=new Avalonia.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
     tick.Tick+=(_,_)=>RefreshAll();
     tick.Start();
     vm.Updated+=RefreshAll;
     cleanup.Add(()=>{vm.Updated-=RefreshAll;tick.Stop();});
     RefreshAll();
     root.Children.Add(ColumnsWithLimit(2,providers.ToArray()));
     return root;
 }
}
