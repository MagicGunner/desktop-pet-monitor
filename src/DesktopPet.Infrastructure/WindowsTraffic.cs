using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.Win32;

namespace DesktopPet.Infrastructure;

public sealed class ProxyEndpoints
{
    readonly HashSet<IPEndPoint> known = [];
    public bool Any => known.Count>0;
    public bool Incomplete {get;private set;}

    public void Add(string? settings)
    {
        if(string.IsNullOrWhiteSpace(settings))return;
        foreach(var item in settings.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var value=item[(item.IndexOf('=')+1)..];
            if(!Uri.TryCreate(value.Contains("://")?value:"http://"+value,UriKind.Absolute,out var uri) || uri.Port<=0)
            {Incomplete=true;continue;}
            if(uri.Host.Equals("localhost",StringComparison.OrdinalIgnoreCase))
            {
                known.Add(new(IPAddress.Loopback,uri.Port));
                known.Add(new(IPAddress.IPv6Loopback,uri.Port));
            }
            else if(IPAddress.TryParse(uri.DnsSafeHost,out var ip))known.Add(new(Normalize(ip),uri.Port));
            else Incomplete=true; // Never perform DNS lookups from the monitor.
        }
    }

    static IPAddress Normalize(IPAddress ip)=>ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip;
    public TrafficRoute? Match(IPAddress remote,int port)
    {
        remote=Normalize(remote);
        if(known.Count>0 && known.Contains(new(remote,port)))return TrafficRoute.MatchedProxy;
        // Drop ordinary IPC, including the reverse leg of a local proxy.
        if(IPAddress.IsLoopback(remote))return null;
        return Incomplete ? TrafficRoute.Unknown : TrafficRoute.Unmatched;
    }

    public static ProxyEndpoints Read()
    {
        var result=new ProxyEndpoints();
        if(OperatingSystem.IsWindows())
        {
            try
            {
                using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
                if(key?.GetValue("ProxyEnable") is 1)result.Add(key.GetValue("ProxyServer") as string);
                if(key?.GetValue("AutoConfigURL") is string {Length:>0})result.Incomplete=true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){result.Incomplete=true;}
        }
        foreach(var key in new[]{"HTTP_PROXY","HTTPS_PROXY","ALL_PROXY"})result.Add(Environment.GetEnvironmentVariable(key));
        return result;
    }
}

public static class WindowsTraffic
{
    static readonly Guid Provider = new("7dd42a49-5329-4832-8dfd-43d979153a88");
    static string ProcessName(int pid)
    {
        try {using var process=Process.GetProcessById(pid);return process.ProcessName;}
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {return $"PID {pid}";}
    }

    // Microsoft-Windows-Kernel-Network send/receive events, TCP and UDP, IPv4 and IPv6.
    public static bool Parse(int id,ReadOnlySpan<byte> data,ProxyEndpoints proxy,
        out int pid,out TrafficBytes bytes,out TrafficRoute route)
    {
        pid=0;bytes=default;route=default;
        if(id is not (10 or 11 or 26 or 27 or 42 or 43 or 58 or 59))return false;
        bool receive=(id&1)!=0;
        int length=(id&16)==0?4:16;
        if(data.Length<12+2*length)return false;
        pid=BinaryPrimitives.ReadInt32LittleEndian(data);
        var count=BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        if(count==0||pid<=0)return false;
        var remote=new IPAddress(data.Slice(8+(receive?length:0),length));
        var port=BinaryPrimitives.ReadUInt16BigEndian(data[(8+2*length+(receive?2:0))..]);
        if(proxy.Match(remote,port) is not {} match)return false;
        route=match;
        bytes=receive ? new(count,0) : new(0,count);
        return true;
    }

    public static void Collect(Action<TrafficView> publish,CancellationToken token,ProxyEndpoints? fixedProxy=null)
    {
        var ledger=new TrafficLedger();
        var proxy=fixedProxy??ProxyEndpoints.Read();
        var names=new Dictionary<int,(long Time,string Name)>();
        using var session=new TraceEventSession($"DesktopPet-Traffic-{Environment.ProcessId}-{Guid.NewGuid():N}",
            TraceEventSessionOptions.Create|TraceEventSessionOptions.NoRestartOnCreate);
        session.BufferSizeMB=8;
        session.EnableProvider(Provider);
        var since=DateTimeOffset.Now;
        var source=session.Source;
        source.AllEvents+=e=>
        {
            if(e.ProviderGuid!=Provider || !Parse((int)e.ID,e.EventData(),Volatile.Read(ref proxy),out var pid,out var bytes,out var route))return;
            long now=Environment.TickCount64;
            if(!names.TryGetValue(pid,out var entry) || now-entry.Time>3000)
            {
                if(names.Count>=4096)names.Clear();
                names[pid]=entry=(now,ProcessName(pid));
            }
            ledger.Add(entry.Name,bytes,route);
        };
        using var cancel=token.Register(()=>source.StopProcessing());
        var pump=Task.Factory.StartNew(()=>source.Process(),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        try
        {
            int tick=0;
            do
            {
                if(tick++==10){Volatile.Write(ref proxy,fixedProxy??ProxyEndpoints.Read());tick=0;}
                publish(new(TrafficMode.Measured,ledger.Snapshot(),since,session.EventsLost,proxy.Any));
            }while(!token.WaitHandle.WaitOne(1000)&&!pump.IsCompleted);
        }
        finally
        {
            source.StopProcessing();
            session.Stop();
            pump.GetAwaiter().GetResult();
        }
    }

    [DllImport("iphlpapi.dll")]
    static extern int GetExtendedTcpTable([Out] byte[] table,ref int size,int sort,int family,int kind,int reserved);

    public static TrafficView Connections(string? error)
    {
        var proxy=ProxyEndpoints.Read();
        var ledger=new TrafficLedger();
        var names=new Dictionary<int,string>();
        bool success=false;
        foreach(var (family,stride) in new[]{(2,24),(23,56)})
        {
            var size=65536;
            for(int attempt=0;attempt<3 && size is >0 and <=16777216;attempt++)
            {
                var table=new byte[size];
                int status=GetExtendedTcpTable(table,ref size,0,family,5,0);
                if(status==122)continue;
                if(status!=0)break;
                success=true;
                var count=BitConverter.ToInt32(table);
                for(int i=0;i<count && 4+(i+1)*stride<=size;i++)
                {
                    var row=table.AsSpan(4+i*stride,stride);
                    if(BitConverter.ToInt32(row[(family==2?0:48)..])!=5)continue;
                    var remote=new IPAddress(family==2?row.Slice(12,4):row.Slice(24,16));
                    int port=BinaryPrimitives.ReadUInt16BigEndian(row[(family==2?16:44)..]);
                    if(proxy.Match(remote,port) is not {} route)continue;
                    var pid=BitConverter.ToInt32(row[^4..]);
                    if(!names.TryGetValue(pid,out var name))names[pid]=name=ProcessName(pid);
                    ledger.Add(name,default,route,1);
                }
                break;
            }
        }
        return new(success?TrafficMode.Connections:TrafficMode.Unavailable,ledger.Snapshot(),HasProxy:proxy.Any,Error:error);
    }
}
