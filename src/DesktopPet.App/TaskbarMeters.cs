using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

// The preview and the live overlay use the same controls and cached provider snapshots.
internal sealed class TaskbarMeters(MonitorViewModel vm, Action? refresh=null, Action? traffic=null) : StackPanel
{
    TaskbarItem[] items=[];
    readonly List<Action<DateTimeOffset>> paint=[];
    static readonly Lazy<Avalonia.Input.Cursor> hand=new(()=>new(Avalonia.Input.StandardCursorType.Hand));
    (TaskbarMetric Metric,string? Group)[] layout=[];
    public bool Empty=>items.Length==0;

    public void Configure(bool vertical=false)
    {
        Orientation=vertical?Orientation.Vertical:Orientation.Horizontal;
        VerticalAlignment=VerticalAlignment.Center;
        Spacing=vertical?5:9;
        items=vm.Settings.TaskbarItems.Where(i=>i.Enabled).Select(i=>i with {}).ToArray();
        layout=[];
        Children.Clear();
        paint.Clear();
        Update();
    }

    IEnumerable<(TaskbarMetric,string?)> LayoutKeys()
    {
        foreach(var item in items)
        {
            if(item.IsAi && vm.IsProviderEnabled(item.Provider) &&
                vm.AiSnapshots.TryGetValue(item.Provider,out var snapshot) && snapshot.Windows.Count>0)
            {
                foreach(var group in snapshot.Windows.Select(w=>w.GroupId).Distinct())
                    yield return (item.Metric,group);
            }
            else yield return (item.Metric,null);
        }
    }

    public bool Update()
    {
        var next=LayoutKeys().ToArray();
        var changed=!next.SequenceEqual(layout);
        if(changed)
        {
            layout=next;
            paint.Clear();
            Children.Clear();
            StackPanel? pair=null;
            foreach(var (metric,group) in layout)
            {
                var item=items.First(i=>i.Metric==metric);
                if(item.IsAi)
                {
                    pair=null;
                    Children.Add(Mini(item,group));
                }
                else
                {
                    if(pair==null)
                    {
                        pair=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                        Children.Add(pair);
                    }
                    pair.Children.Add(Readout(item));
                    if(pair.Children.Count==2)pair=null;
                }
            }
        }
        var now=DateTimeOffset.Now;
        foreach(var action in paint)action(now);
        return changed;
    }

    static void Activate(Control target,Action? click)
    {
        if(click==null)return;
        target.Cursor=hand.Value;
        target.PointerPressed+=(_,e)=>
        {
            if(!e.GetCurrentPoint(target).Properties.IsLeftButtonPressed)return;
            e.Handled=true;
            click();
        };
    }

    Control Readout(TaskbarItem item)
    {
        var network=item.Metric is TaskbarMetric.Download or TaskbarMetric.Upload;
        var text=new TextBlock{FontSize=item.FontSize,Foreground=UiTheme.ResolveMetricBrush(item.Color,false),
            FontWeight=FontWeight.SemiBold,Text=network?"↓ 999.99 MiB/s":"RAM 100.0%"};
        text.Measure(Size.Infinity);
        text.Width=Math.Ceiling(text.DesiredSize.Width)+3;
        if(network)Activate(text,traffic);
        string Percent(string id)=>vm.Metrics.GetValueOrDefault(id)?.Value is double n?$"{n:0.#}%":"—";
        paint.Add(_=>
        {
            var value=item.Metric switch
            {
                TaskbarMetric.Cpu=>"CPU "+Percent("cpu"),
                TaskbarMetric.Memory=>"RAM "+Percent("memory"),
                TaskbarMetric.Download=>"↓ "+vm.SpeedText("network.down"),
                _=>"↑ "+vm.SpeedText("network.up")
            };
            if(text.Text!=value)text.Text=value;
        });
        return text;
    }

    Control Mini(TaskbarItem item,string? group)
    {
        var provider=item.Provider;
        var name=provider=="codex"?"Codex":"Antigravity";
        var config=new WidgetConfig{Color=item.Color,GaugeThickness=3.5};
        var ring=new QuotaGaugeView.RingDrawing{Width=38,Height=38,MiniWeeklyColor=item.WeeklyColor};
        var id=new TextBlock{FontWeight=FontWeight.Bold,FontSize=Math.Min(12,item.FontSize),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var first=new TextBlock{FontSize=item.FontSize,FontWeight=FontWeight.SemiBold};
        var second=new TextBlock{FontSize=item.FontSize,FontWeight=FontWeight.SemiBold};
        var values=new StackPanel{Width=Math.Ceiling(item.FontSize*3.5),VerticalAlignment=VerticalAlignment.Center,Children={first,second}};
        var horizontal=Orientation==Orientation.Horizontal;
        var block=new StackPanel{Orientation=Orientation,Spacing=horizontal?2:0,
            VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,
            Children={new Grid{Children={ring,id}},values}};
        Activate(block,refresh);
        paint.Add(now=>
        {
            var windows=vm.QuotaWindows(provider,now).Where(w=>w.GroupId==group).ToArray();
            var status=QuotaGaugeView.ResolveProviderStatus(vm.IsProviderEnabled(provider),
                vm.AiSnapshots.GetValueOrDefault(provider),windows);
            var querying=vm.AiRefreshing.Contains(provider);
            var english=vm.Settings.Language=="en";
            var title=windows.FirstOrDefault()?.GroupName??"";
            var shortName=provider=="codex"?"C":title.Contains("Gemini",StringComparison.OrdinalIgnoreCase)?"G":
                title.Contains("Claude",StringComparison.OrdinalIgnoreCase)?"3P":"A";
            id.Text=querying?"…":shortName;
            var available=windows.Where(w=>w.Status==QuotaStatus.Available&&w.HasValue).ToArray();
            var arcs=QuotaRing.Select(status==QuotaStatus.Available?available:[],QuotaRingMode.Auto);
            ring.Update(arcs,config,UiPalette.Dark,arcs.Count==0);
            id.Foreground=arcs.Count==0?UiPalette.Dark.TextMuted:Brushes.White;
            first.Text=arcs.Count>0?$"{arcs[0].Window.RemainingPercent:0.#}%":"—";
            first.Foreground=arcs.Count==0?UiPalette.Dark.TextMuted:UiTheme.ResolveMetricBrush(
                arcs[0].Window.DurationMinutes==10080?item.WeeklyColor:item.Color,false);
            second.IsVisible=arcs.Count==2;
            second.Foreground=UiTheme.ResolveMetricBrush(item.WeeklyColor,false);
            if(arcs.Count==2)second.Text=$"{arcs[1].Window.RemainingPercent:0.#}%";
            var hint=name+(title.Length>0&&title!=name?" · "+title:"");
            if(querying)hint+=english?" · Refreshing…":" · 刷新中…";
            else if(arcs.Count==0)hint+=" · "+QuotaGaugeView.StatusText(status,english);
            foreach(var w in windows)
                hint+="\n"+w.Label+"  "+(w.Status==QuotaStatus.Available&&w.HasValue
                    ? $"{w.RemainingPercent:0.#}%  "+UiTheme.FormatCountdown(w,now)
                    : QuotaGaugeView.StatusText(w.Status,english));
            if(refresh!=null)hint+=english?"\nClick to refresh":"\n单击刷新流量和额度";
            if(!Equals(ToolTip.GetTip(block),hint))ToolTip.SetTip(block,hint);
        });
        return block;
    }
}
