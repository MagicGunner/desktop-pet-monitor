using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;

public class TrafficTests
{
    [Fact] public void InterfacesHaveIndependentBaselinesAndNoRestartSpike()
    {
        var counters=new TrafficCounters();
        counters.Update(new(){["a"]=new(300,600)});
        Assert.Equal(0,counters.Session.Total);
        counters.Update(new(){["a"]=new(325,616),["b"]=new(20000,200)});
        counters.Update(new(){["a"]=new(1,2),["b"]=new(20001,209)});
        counters.Update(new(){["b"]=new(20001,209)});
        counters.Update(new(){["a"]=new(50000,6000)});
        Assert.Equal(new TrafficBytes(26,25),counters.Session);
        Assert.Equal("1 MiB",TrafficBytes.Format(1048576));
    }

    [Theory]
    [InlineData(10)] [InlineData(11)] [InlineData(26)] [InlineData(27)]
    [InlineData(42)] [InlineData(43)] [InlineData(58)] [InlineData(59)]
    public void DecodeEtwTrafficByDirectionAndRemoteEndpoint(int id)
    {
        var proxy=new ProxyEndpoints();
        proxy.Add("http=127.0.0.1:8900;https=[::1]:8900");
        var data=new byte[60];
        bool receive=id%2!=0;
        var ip=(id&16)==0?IPAddress.Loopback:IPAddress.IPv6Loopback;
        int size=ip.GetAddressBytes().Length;
        BinaryPrimitives.WriteInt32LittleEndian(data,45);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4),987);
        ip.GetAddressBytes().CopyTo(data,8+(receive?size:0));
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(8+2*size+(receive?2:0)),8900);
        Assert.True(WindowsTraffic.Parse(id,data,proxy,out int pid,out var amount,out var route));
        Assert.Equal(45,pid);
        Assert.Equal(TrafficRoute.MatchedProxy,route);
        Assert.Equal(receive?new TrafficBytes(987,0):new TrafficBytes(0,987),amount);
        Assert.False(WindowsTraffic.Parse(id,data.AsSpan(0,10),proxy,out _,out _,out _));
        Assert.False(WindowsTraffic.Parse(14,data,proxy,out _,out _,out _));
    }

    [Fact] public void ProxyRequiresExactEndpointAndOrdinaryLoopbackIsExcluded()
    {
        var proxy=new ProxyEndpoints();
        proxy.Add("http://localhost:8080;https=192.0.2.1:8443");
        Assert.Null(proxy.Match(IPAddress.Loopback,8081));
        Assert.Equal(TrafficRoute.MatchedProxy,proxy.Match(IPAddress.Loopback.MapToIPv6(),8080));
        Assert.Equal(TrafficRoute.Unmatched,proxy.Match(IPAddress.Parse("192.0.2.2"),8443));
        proxy.Add("proxy.example:8080");
        Assert.Equal(TrafficRoute.Unknown,proxy.Match(IPAddress.Parse("192.0.2.2"),8443));
    }

    [Fact] public void MixedRoutesKeepTheirOwnByteCounts()
    {
        var rows=new TrafficLedger();
        rows.Add("Browser",new(50,100),TrafficRoute.MatchedProxy);
        rows.Add("Chat",new(12,8),TrafficRoute.Unknown);
        rows.Add("Browser",new(40,10),TrafficRoute.Unmatched);
        var first=rows.Snapshot().First();
        Assert.Equal("Browser",first.Name);
        Assert.Equal(200,first.Bytes.Total);
        Assert.Equal(150,first.ProxyBytes);
        Assert.Equal(TrafficRoute.MatchedProxy|TrafficRoute.Unmatched,first.Route);
        rows.Add("Chat",new(30,9),TrafficRoute.MatchedProxy);
        var chat=rows.Snapshot().Single(r=>r.Name=="Chat");
        Assert.Equal(TrafficRoute.Unknown|TrafficRoute.MatchedProxy,chat.Route);
        Assert.Equal(39,chat.ProxyBytes);
    }

    [Fact] public void NetTopRowsKeepPidAndIgnoreHeaders()
    {
        var rows=TrafficMonitor.ParseMac(",bytes_in,bytes_out,\nCode.Helper.123,34567,998,\ninvalid,x,2,");
        Assert.Equal(new TrafficBytes(34567,998),Assert.Single(rows).Value);
    }

    [Fact] public async Task WindowsCollectorOrPermissionFallback()
    {
        if(!OperatingSystem.IsWindows())return;
        using var identity=WindowsIdentity.GetCurrent();
        if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            Assert.Equal(TrafficMode.Connections,WindowsTraffic.Connections(null).Mode);
            Assert.False(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true",
                "The Windows CI runner must exercise real ETW metering.");
            return;
        }

        // An elevated Windows runner can exercise the actual ETW provider without a UAC dialog.
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        var proxy=new ProxyEndpoints();
        proxy.Add("127.0.0.1:"+port);
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(18));
        var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var measured=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker=Task.Run(()=>WindowsTraffic.Collect(view=>
        {
            started.TrySetResult();
            if(view.Apps.Any(a=>a.ProxyBytes>=8192+1024 && a.Bytes.Up>=8192 && a.Bytes.Down>=1024))
                measured.TrySetResult();
        },stop.Token,proxy));
        try
        {
            await Task.WhenAny(started.Task,worker).WaitAsync(stop.Token);
            if(worker.IsCompleted)await worker;
            using var client=new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback,port,stop.Token);
            using var peer=await listener.AcceptTcpClientAsync(stop.Token);
            var payload=new byte[8192];
            for(int i=0;i<20&&!measured.Task.IsCompleted;i++)
            {
                await client.GetStream().WriteAsync(payload,stop.Token);
                await peer.GetStream().ReadExactlyAsync(payload,stop.Token);
                await peer.GetStream().WriteAsync(payload.AsMemory(0,1024),stop.Token);
                await client.GetStream().ReadExactlyAsync(payload.AsMemory(0,1024),stop.Token);
                await Task.Delay(450,stop.Token);
            }
            Assert.True(measured.Task.IsCompleted,"No classified two-way TCP traffic from Kernel-Network");
        }
        finally {await stop.CancelAsync();await worker.WaitAsync(TimeSpan.FromSeconds(10));}
    }
}
