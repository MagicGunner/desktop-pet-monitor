using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    Control TrafficPage()
    {
        string T(string zh,string en)=>vm.Settings.Language=="en"?en:zh;
        var body=Column(0);
        var summary=Section(L("本次运行","This session"),
            T($"从 {vm.StartedAt:HH:mm:ss} 开始累计，退出清零",$"Counting since {vm.StartedAt:HH:mm:ss}. Resets on exit."));
        var numbers=new[]{"network.received","network.sent","network.total"};
        var values=numbers.Select(_=>new TextBlock{FontSize=19,FontWeight=FontWeight.SemiBold,
            Foreground=Palette.AccentBright,TextWrapping=TextWrapping.Wrap}).ToArray();
        var labels=new[]{T("↓ 下载","↓ Download"),T("↑ 上传","↑ Upload"),T("合计","Total")};
        summary.Children.Add(EqualRow(values.Select((value,i)=>
        {
            var tile=Column(4);
            tile.Children.Add(Caption(labels[i]));
            tile.Children.Add(value);
            return (Control)SubCard(tile);
        }).ToArray()));
        var rates=Text("");
        summary.Children.Add(rates);
        void UpdateTotals()
        {
            rates.Text=T("实时网速","Live speed")+"    ↓ "+vm.SpeedText("network.down")+"    ↑ "+vm.SpeedText("network.up");
            for(int i=0;i<values.Length;i++)values[i].Text=vm.TrafficText(numbers[i]);
        }
        UpdateTotals();
        vm.Updated+=UpdateTotals;
        bool closed=false;
        cleanup.Add(()=>{closed=true;vm.Updated-=UpdateTotals;});
        summary.Children.Add(Caption(T("统计所有在线非回环网卡。虚拟网卡、VPN 和代理转发可能重复计数，应用合计与网卡读数会有差异。",
            "All active non-loopback adapters. VPNs, virtual adapters and proxy forwarding can count traffic twice. App totals may differ.")));
        summary.Children.Add(Divider());
        summary.Children.Add(Caption(T("悬停面板网速显示","Live speeds on dashboard")));
        Toggle(summary,T("显示下载速度","Show download speed"),vm.Settings.ShowDownloadSpeed,v=>vm.Settings.ShowDownloadSpeed=v);
        Toggle(summary,T("显示上传速度","Show upload speed"),vm.Settings.ShowUploadSpeed,v=>vm.Settings.ShowUploadSpeed=v);
        body.Children.Add(ColumnsWithLimit(2,Card(summary),NetworkTools()));

        var section=Section(L("应用流量","App traffic"));
        var note=Text("");
        var details=Caption("");
        var rows=Column(6);
        var search=new TextBox{PlaceholderText=T("按应用名筛选","Filter by app"),MinHeight=34};
        var sort=new ComboBox{ItemsSource=new[]{T("合计优先","By total"),T("下载优先","By download"),T("上传优先","By upload"),T("代理优先","By proxy")},SelectedIndex=0};
        TrafficView? view=null;
        int limit=50;
        Button more=null!;
        more=StyledButton(T("显示更多","Show more"),()=>{limit+=50;Render();});
        more.IsVisible=false;
        void Render()
        {
            if(view is null || closed)return;
            rows.Children.Clear();
            bool counted=view.Mode==TrafficMode.Measured;
            var filtered=view.Apps.Where(a=>a.Name.Contains(search.Text?.Trim()??"",StringComparison.OrdinalIgnoreCase));
            var apps=filtered.OrderByDescending(a=>sort.SelectedIndex switch
            {
                3=>a.Route.HasFlag(TrafficRoute.MatchedProxy)?a.ProxyBytes+1:0,
                1=>a.Bytes.Down,2=>a.Bytes.Up,_=>counted?a.Bytes.Total:a.Connections
            }).ToArray();
            more.IsVisible=apps.Length>limit;
            foreach(var app in apps.Take(limit))
            {
                var grid=new Grid{ColumnDefinitions=new ColumnDefinitions("*,Auto"),ColumnSpacing=10};
                var left=Column(4);
                var name=Text(app.Name);
                name.FontWeight=FontWeight.SemiBold;
                left.Children.Add(name);
                left.Children.Add(Caption(counted?
                    $"↓ {TrafficBytes.Format(app.Bytes.Down)}    ↑ {TrafficBytes.Format(app.Bytes.Up)}":
                    T($"{app.Connections} 个 TCP 连接",$"{app.Connections} TCP connections")));
                grid.Children.Add(left);
                var right=Column(4);
                right.HorizontalAlignment=HorizontalAlignment.Right;
                Grid.SetColumn(right,1);
                if(counted)
                {
                    var total=Text(TrafficBytes.Format(app.Bytes.Total));
                    total.HorizontalAlignment=HorizontalAlignment.Right;
                    total.FontWeight=FontWeight.SemiBold;
                    right.Children.Add(total);
                }
                var route=app.Route switch
                {
                    TrafficRoute.MatchedProxy=>T("已匹配代理","Proxy matched"),
                    TrafficRoute.Unmatched=>T("未匹配代理","No match"),
                    TrafficRoute.Unknown=>T("代理未知","Unknown"),
                    TrafficRoute.Unknown|TrafficRoute.MatchedProxy=>T("部分匹配，其余未知","Matched + unknown"),
                    TrafficRoute.Unknown|TrafficRoute.Unmatched=>T("部分未知","Partly unknown"),
                    _=>T("混合","Mixed")
                };
                bool proxy=app.Route.HasFlag(TrafficRoute.MatchedProxy);
                if(proxy&&counted)route+=" · "+TrafficBytes.Format(app.ProxyBytes);
                right.Children.Add(UiTheme.Badge(route,proxy?Palette.AccentBright:Palette.TextMuted,Palette.SurfaceBg));
                grid.Children.Add(right);
                rows.Children.Add(SubCard(grid));
            }
            if(apps.Length==0 && view.Mode is TrafficMode.Measured or TrafficMode.Connections)
                rows.Children.Add(Caption(T("暂无符合条件的应用。产生流量后再查询。","No matching activity. Query again after some network use.")));
        }

        bool busy=false;
        Button enable=null!;
        enable=AsyncButton(T("授权采集应用用量","Enable app metering"),async()=>
        {
            await vm.EnableAppTrafficAsync();
            if(!closed)await Query();
        },stretch:false);
        enable.IsVisible=false;
        async Task Query()
        {
            if(busy || closed)return;
            busy=true;
            try
            {
                view=await vm.Traffic.QueryAsync();
                if(closed)return;
                limit=50;
                enable.IsVisible=OperatingSystem.IsWindows() && view.Mode is TrafficMode.Connections or TrafficMode.Unavailable;
                sort.IsVisible=view.Mode==TrafficMode.Measured;
                var status=view.Mode switch
                {
                    TrafficMode.Starting=>T("采集启动中，请稍后查询","Starting. Query again shortly."),
                    TrafficMode.Connections=>T("当前仅显示活跃 TCP 连接。授权后开始累计应用字节，之前的用量无法补算。",
                        "Live TCP connections only. Allow metering to count app bytes from then on."),
                    TrafficMode.Measured=>T($"应用用量从 {view.Since:HH:mm:ss} 开始累计",$"Counting app traffic since {view.Since:HH:mm:ss}"),
                    _=>T("应用统计暂不可用","App metering unavailable")
                };
                if(view.Lost>0)status+=T($" · 丢失 {view.Lost} 个事件，数据不完整",$" · {view.Lost} events lost, partial data");
                if(view.Error=="Cancelled")status+=T(" · 已取消授权"," · Access cancelled");
                else if(view.Error!=null)status+=" · "+view.Error;
                note.Text=$"{DateTime.Now:HH:mm:ss}  ·  {status}";
                details.Text=OperatingSystem.IsMacOS()
                    ? T("按进程采样，短连接可能遗漏，代理路径未知。","Process samples may omit short-lived traffic. Proxy route unknown.")
                    : (view.HasProxy?T("已识别代理端点。","Proxy endpoint detected. "):T("未识别到代理端点。","No proxy endpoint detected. "))+
                      T("按对端 IP 和端口匹配系统与环境变量中的显式代理。未匹配不保证直连，透明代理、TUN 和自动代理可能无法识别。混合表示同时有匹配与未匹配的流量。",
                        "Matches explicit system and environment proxies by IP and port. No match cannot confirm direct routing. TUN, PAC and transparent proxies may be missed. Mixed indicates matched and unmatched activity.");
                Render();
            }
            finally{busy=false;}
        }

        void RefreshOpenPage()=>_=Query();
        vm.TrafficRequested+=RefreshOpenPage;
        cleanup.Add(()=>vm.TrafficRequested-=RefreshOpenPage);
        var refresh=AsyncButton(T("查询应用流量","Query app traffic"),Query,"primary",false);
        refresh.Name="QueryApps";
        section.Children.Add(Row(refresh,enable,sort));
        section.Children.Add(note);
        section.Children.Add(details);
        if(OperatingSystem.IsWindows())
            Toggle(section,T("启动时请求应用流量权限","Request metering access at startup"),vm.Settings.RequestTrafficAccess,
                value=>vm.Settings.RequestTrafficAccess=value,
                T("仅采集进程需要 Windows 授权。关闭此选项下次启动生效。","Only the collector requests Windows approval. Takes effect on next launch."));
        search.TextChanged+=(_,_)=>{limit=50;Render();};
        sort.SelectionChanged+=(_,_)=>Render();
        section.Children.Add(search);
        section.Children.Add(rows);
        section.Children.Add(more);
        body.Children.Add(Card(section));
        _=Query();
        return body;
    }
}
