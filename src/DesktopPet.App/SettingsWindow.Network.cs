using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    Control NetworkTools()
    {
        string T(string zh,string en)=>vm.Settings.Language=="en"?en:zh;
        var tools=Section(L("网络测速与 IP","Speed test & IP"),
            T("手动测速约用 10 MiB，测量与 Cloudflare 之间的 HTTP 延迟和传输速度。代理和 VPN 会影响结果。",
              "Manual test uses about 10 MiB. HTTP latency and throughput to Cloudflare include any proxy or VPN."));
        var lifetime=new CancellationTokenSource();
        var token=lifetime.Token;
        var http=NetworkDiagnostics.CreateClient();
        var diagnostics=new NetworkDiagnostics(http);
        cleanup.Add(()=>{lifetime.Cancel();http.Dispose();lifetime.Dispose();});
        var labels=new[]{T("HTTP 延迟","HTTP latency"),T("↓ 下载","↓ Download"),T("↑ 上传","↑ Upload")};
        var values=labels.Select(_=>Text("—")).ToArray();
        tools.Children.Add(EqualRow(labels.Select((label,i)=>
        {
            var tile=Column(4);
            tile.Children.Add(Caption(label));
            values[i].FontSize=18;
            values[i].Foreground=Palette.AccentBright;
            values[i].FontWeight=FontWeight.SemiBold;
            tile.Children.Add(values[i]);
            return (Control)SubCard(tile);
        }).ToArray()));
        CancellationTokenSource? run=null;
        var cancel=StyledButton(T("取消","Cancel"),()=>run?.Cancel(),stretch:false);
        cancel.IsVisible=false;
        var status=Caption("");
        status.VerticalAlignment=VerticalAlignment.Center;
        var test=AsyncButton(T("开始测速","Start speed test"),async()=>
        {
            using var request=CancellationTokenSource.CreateLinkedTokenSource(token);
            run=request;
            foreach(var value in values)value.Text="…";
            status.Text=T("正在测速…","Measuring…");
            cancel.IsVisible=true;
            var results=new Progress<NetworkSample>(sample=>
            {
                if(token.IsCancellationRequested||request.IsCancellationRequested)return;
                values[(int)sample.Stage].Text=sample.Value is double n
                    ? (sample.Stage==TestStage.Latency?$"{n:0.0} ms":$"{n:0.00} Mbps")
                    : T("测量失败","Failed");
            });
            try
            {
                await diagnostics.MeasureAsync(results,request.Token);
                status.Text=T("测试结束","Test finished")+" · "+DateTime.Now.ToString("HH:mm:ss");
            }
            catch(OperationCanceledException)
            {
                foreach(var value in values.Where(v=>v.Text=="…"))value.Text="—";
                status.Text=T("已取消","Cancelled");
            }
            finally{cancel.IsVisible=false;run=null;}
        },"primary",false);
        test.Name="TestSpeed";
        tools.Children.Add(Row(test,cancel,status));
        tools.Children.Add(Divider());
        var local=Column(4);
        var external=Column(4);
        async Task RefreshLocal()
        {
            try
            {
                var list=await Task.Run(NetworkDiagnostics.LocalAddresses);
                if(token.IsCancellationRequested)return;
                local.Children.Clear();
                foreach(var row in list)CopyPath(local,row.Address,row.Label);
                if(list.Length==0)local.Children.Add(Caption(T("没有可用的本机地址","No local addresses")));
            }
            catch(Exception){local.Children.Clear();local.Children.Add(Caption(T("读取本机地址失败","Local addresses unavailable")));}
        }
        var refresh=AsyncButton(T("刷新本机 IP","Refresh local IP"),RefreshLocal,stretch:false);
        var lookup=AsyncButton(T("查询公网 IP","Get public IP"),async()=>
        {
            external.Children.Clear();
            external.Children.Add(Caption(T("正在查询…","Looking up…")));
            try
            {
                var address=await diagnostics.PublicAddressAsync(token);
                if(token.IsCancellationRequested)return;
                external.Children.Clear();
                CopyPath(external,address.ToString(),T("公网出口 IP","Public IP"));
            }
            catch(Exception e) when(e is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
            {
                external.Children.Clear();
                external.Children.Add(Caption(T("公网 IP 查询失败，请检查网络后重试。","Public IP unavailable. Check your network and retry.")));
            }
        },stretch:false);
        lookup.Name="PublicIP";
        tools.Children.Add(Row(refresh,lookup));
        tools.Children.Add(Caption(T("公网查询会连接 Cloudflare，显示该服务看到的出口地址。","Public lookup connects to Cloudflare and shows the address it sees.")));
        tools.Children.Add(external);
        tools.Children.Add(local);
        _=RefreshLocal();
        return Card(tools);
    }
}
