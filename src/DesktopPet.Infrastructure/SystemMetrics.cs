using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;
public sealed class SystemMetrics : ISystemMetrics
{
    ulong lastIdle,lastTotal;
    uint hostPort;
    readonly TrafficCounters network=new();
    long lastTick;
    public async Task<IReadOnlyDictionary<string,MetricValue>> SampleAsync(CancellationToken token)
    {
        var result=new Dictionary<string,MetricValue> { ["gpu"]=new(null,"%","不支持 / Unsupported"),["cpu.temp"]=new(null,"°C","不支持 / Unsupported"),["gpu.temp"]=new(null,"°C","不支持 / Unsupported") };
        try
        {
            if(OperatingSystem.IsWindows())
            {
                if(!GetSystemTimes(out var idle,out var kernel,out var user)) throw new IOException("GetSystemTimes failed");
                var total=kernel+user; var delta=total-lastTotal;
                result["cpu"]=new(lastTotal==0||delta==0?null:Math.Clamp(100d*(delta-(idle-lastIdle))/delta,0,100),"%"); lastTotal=total; lastIdle=idle;
                var memory=new MemoryStatus { Length=(uint)Marshal.SizeOf<MemoryStatus>() };
                if(!GlobalMemoryStatusEx(ref memory)) throw new IOException("GlobalMemoryStatusEx failed");
                result["memory"]=new(100d*(memory.Total-memory.Available)/memory.Total,"%");
                result["memory.used"]=new((memory.Total-memory.Available)/1073741824d,"GiB"); result["memory.total"]=new(memory.Total/1073741824d,"GiB");
            }
            else if(OperatingSystem.IsMacOS())
            {
                uint count=4; var ticks=new uint[4];
                if(hostPort==0)hostPort=mach_host_self();
                if(host_statistics(hostPort,3,ticks,ref count)!=0) throw new IOException("host_statistics failed");
                ulong total=ticks.Aggregate(0UL,(a,b)=>a+b), idle=ticks[2];
                result["cpu"]=new(lastTotal==0||total<=lastTotal?null:Math.Clamp(100d*(total-lastTotal-(idle-lastIdle))/(total-lastTotal),0,100),"%"); lastTotal=total;lastIdle=idle;
                var totalText=await ProcessRunner.ReadAsync("/usr/sbin/sysctl",["-n","hw.memsize"],token);
                var vm=await ProcessRunner.ReadAsync("/usr/bin/vm_stat",[],token);
                var page=System.Text.RegularExpressions.Regex.Match(vm,@"page size of (\d+) bytes");
                double pages(string key) { var m=System.Text.RegularExpressions.Regex.Match(vm,key+@":\s+(\d+)"); return m.Success?double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture):0; }
                var totalBytes=double.Parse(totalText.Trim(),CultureInfo.InvariantCulture);
                var available=(pages("Pages free")+pages("Pages inactive")+pages("Pages speculative"))*double.Parse(page.Groups[1].Value,CultureInfo.InvariantCulture);
                result["memory"]=new(Math.Clamp(100*(totalBytes-available)/totalBytes,0,100),"%"); result["memory.used"]=new((totalBytes-available)/1073741824,"GiB"); result["memory.total"]=new(totalBytes/1073741824,"GiB");
            }
        }
        catch(Exception e) when(e is not OperationCanceledException) { result.TryAdd("cpu",new(null,"%","暂无数据 / Unavailable")); result.TryAdd("memory",new(null,"%","暂无数据 / Unavailable")); }
        try
        {
            var now=Stopwatch.GetTimestamp(); var dt=lastTick==0?0:Stopwatch.GetElapsedTime(lastTick,now).TotalSeconds;
            Dictionary<string,TrafficBytes> current=[];
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback))
            {
                try { var s=nic.GetIPStatistics(); current[nic.Id]=new(s.BytesReceived,s.BytesSent); } catch(NetworkInformationException) { }
            }
            var delta=network.Update(current);
            result["network.down"]=new(dt==0?null:delta.Down/dt/1024,"KiB/s");
            result["network.up"]=new(dt==0?null:delta.Up/dt/1024,"KiB/s");
            result["network.received"]=new(network.Session.Down,"B");
            result["network.sent"]=new(network.Session.Up,"B");
            result["network.total"]=new(network.Session.Total,"B");
            lastTick=now;
        }
        catch(NetworkInformationException) { result["network.down"]=new(null,"","Unavailable"); result["network.up"]=new(null,"","Unavailable"); }
        result["clock"]=new(null,"",DateTime.Now.ToString("HH:mm:ss"));return result;
    }
    [DllImport("kernel32.dll")][return:MarshalAs(UnmanagedType.Bool)] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Length,Load; public ulong Total,Available,PageTotal,PageAvailable,VirtualTotal,VirtualAvailable,Extended; }
    [DllImport("kernel32.dll")][return:MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("/usr/lib/libSystem.dylib")] static extern uint mach_host_self();
    [DllImport("/usr/lib/libSystem.dylib")] static extern int host_statistics(uint host,int flavor,[Out] uint[] info,ref uint count);
}
public static class ProcessRunner
{
    public static async Task<string> ReadAsync(string executable,IEnumerable<string> args,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var info=new ProcessStartInfo(executable){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true}; foreach(var a in args) info.ArgumentList.Add(a);
        using var p=Process.Start(info)??throw new IOException("Cannot start process");
        try
        {
            var output=p.StandardOutput.ReadToEndAsync(timeout.Token);
            var error=p.StandardError.ReadToEndAsync(timeout.Token);
            await p.WaitForExitAsync(timeout.Token);
            var text=await output;
            var diagnostic=await error;
            if(p.ExitCode!=0)
            {
                if(QuotaJson.IsLoginError(diagnostic)||QuotaJson.IsLoginError(text))throw new UnauthorizedAccessException();
                throw new IOException("CLI returned "+p.ExitCode);
            }
            return text;
        }
        finally { await StopAsync(p); }
    }
    internal static async Task StopAsync(Process process)
    {
        try { if(!process.HasExited)process.Kill(entireProcessTree:true); }
        catch(InvalidOperationException) when(process.HasExited) { }
        await process.WaitForExitAsync();
    }
}
