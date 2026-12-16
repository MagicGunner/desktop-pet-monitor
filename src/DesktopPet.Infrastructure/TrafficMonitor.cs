using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using DesktopPet.Core;
using Microsoft.Win32.SafeHandles;

namespace DesktopPet.Infrastructure;

public sealed class TrafficMonitor
{
    volatile TrafficView latest=new(TrafficMode.Starting,[]);
    Task collector=Task.CompletedTask;
    int enabling;
    public TrafficView Current => latest;

    public Task<TrafficView> QueryAsync()=>Task.Run(()=>
    {
        var view=latest;
        return OperatingSystem.IsWindows() && view.Mode==TrafficMode.Connections
            ? WindowsTraffic.Connections(view.Error) : view;
    });

    public void Start(CancellationToken token,bool prompt=false)
    {
        if(OperatingSystem.IsMacOS()){_=Task.Run(()=>MonitorMac(token));return;}
        if(!OperatingSystem.IsWindows()){latest=new(TrafficMode.Unavailable,[]);return;}
        collector=Task.Factory.StartNew(()=>
        {
            try{WindowsTraffic.Collect(v=>latest=v,token);}
            catch(Exception e)
            {
                latest=new(TrafficMode.Connections,[],Error:e is UnauthorizedAccessException || (e.HResult&0xffff)==5 ? null:e.GetType().Name);
                if(prompt && !token.IsCancellationRequested)_=EnableAsync(token);
            }
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }

    // Let the Windows collector close its real-time ETW session before process shutdown.
    public void WaitForShutdown()=>collector.Wait(TimeSpan.FromSeconds(3));

    // Opt-in UAC only for the collector. The desktop process never receives elevated privileges.
    public Task EnableAsync(CancellationToken token)
    {
        if(!OperatingSystem.IsWindows()||latest.Mode!=TrafficMode.Connections||
            Interlocked.Exchange(ref enabling,1)!=0)return Task.CompletedTask;
        var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        latest=new(TrafficMode.Starting,[]);
        _=Task.Run(async ()=>
        {
            try
            {
                var nonce=Guid.NewGuid().ToString("N");
                using var server=new NamedPipeServerStream("DesktopPet-"+nonce,PipeDirection.In,1,
                    PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                using var helper=Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
                {
                    UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,
                    Arguments=$"--traffic-helper {Environment.ProcessId} {nonce}"
                }) ?? throw new IOException();
                using var wait=CancellationTokenSource.CreateLinkedTokenSource(token);
                wait.CancelAfter(TimeSpan.FromSeconds(20));
                await server.WaitForConnectionAsync(wait.Token);
                if(!GetNamedPipeClientProcessId(server.SafePipeHandle,out var pid) || pid!=helper.Id)
                    throw new IOException();
                using var reader=new StreamReader(server);
                while(!token.IsCancellationRequested)
                {
                    var line=await reader.ReadLineAsync(wait.Token)??throw new EndOfStreamException();
                    latest=JsonSerializer.Deserialize<TrafficView>(line)??throw new InvalidDataException();
                    ready.TrySetResult();
                    wait.CancelAfter(TimeSpan.FromSeconds(15));
                }
            }
            catch(Exception e)
            {
                latest=new(TrafficMode.Connections,[],Error:e is System.ComponentModel.Win32Exception {NativeErrorCode:1223}
                    ? "Cancelled" : e.GetType().Name);
            }
            finally{Interlocked.Exchange(ref enabling,0);ready.TrySetResult();}
        });
        return ready.Task;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint pid);
    [DllImport("kernel32.dll")]
    static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);

    public static int RunHelper(string[] args)
    {
        if(!OperatingSystem.IsWindows() || args.Length!=3 || !int.TryParse(args[1],out int parent) ||
            !Guid.TryParseExact(args[2],"N",out var key)) return 2;
        try
        {
            using var app=Process.GetProcessById(parent);
            if(!string.Equals(app.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))return 2;
            using var client=new NamedPipeClientStream(".","DesktopPet-"+key.ToString("N"),PipeDirection.Out,
                PipeOptions.None,TokenImpersonationLevel.Identification);
            client.Connect(5000);
            if(!GetNamedPipeServerProcessId(client.SafePipeHandle,out var pid)||pid!=parent)return 2;
            using var writer=new StreamWriter(client){AutoFlush=true};
            using var stop=new CancellationTokenSource();
            app.EnableRaisingEvents=true;
            app.Exited+=(_,_)=>stop.Cancel();
            WindowsTraffic.Collect(view=>writer.WriteLine(JsonSerializer.Serialize(view)),stop.Token);
            return 0;
        }
        catch(IOException){return 0;}
        catch(Exception){return 1;}
    }

    async Task MonitorMac(CancellationToken token)
    {
        var ledger=new TrafficLedger();
        Dictionary<string,TrafficBytes>? last=null;
        var since=DateTimeOffset.Now;
        while(!token.IsCancellationRequested)
        {
            try
            {
                var csv=await ProcessRunner.ReadAsync("/usr/bin/nettop",["-n","-P","-x","-L","1","-J","bytes_in,bytes_out"],token);
                var next=ParseMac(csv);
                if(next.Count==0)throw new InvalidDataException();
                if(last!=null)
                {
                    foreach(var (key,bytes) in next)
                    {
                        var delta=bytes.Since(last.GetValueOrDefault(key));
                        if(delta.Total>0)ledger.Add(key[..key.LastIndexOf('.')],delta,TrafficRoute.Unknown);
                    }
                }
                last=next;
                latest=new(TrafficMode.Measured,ledger.Snapshot(),since);
            }
            catch(Exception e) when(e is not OperationCanceledException){latest=new(TrafficMode.Unavailable,[],Error:e.GetType().Name);}
            await Task.Delay(3000,token);
        }
    }

    public static Dictionary<string,TrafficBytes> ParseMac(string csv)
    {
        Dictionary<string,TrafficBytes> result=[];
        foreach(var line in csv.Split('\n'))
        {
            var row=line.Trim().Split(',');
            if(row.Length<3)continue;
            var key=row[0].Trim();
            var dot=key.LastIndexOf('.');
            if(dot>0 && int.TryParse(key[(dot+1)..],out _) && long.TryParse(row[1],out long down)
                && long.TryParse(row[2],out long up) && down>=0 && up>=0)result[key]=new(down,up);
        }
        return result;
    }
}
