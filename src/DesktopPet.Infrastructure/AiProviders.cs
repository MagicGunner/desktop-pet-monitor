using System.Diagnostics;
using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;
public sealed class CodexUsageProvider(Func<string> executable) : IAiUsageProvider
{
    public string ProviderId=>"codex";
    public async Task<AiUsageSnapshot> GetUsageAsync(CancellationToken cancellationToken)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromSeconds(15));
        Process? p=null;
        try
        {
            var si=new ProcessStartInfo(executable()){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};si.ArgumentList.Add("app-server");
            p=Process.Start(si)??throw new IOException("Start failed");
            // Drain stderr without retaining credentials or server diagnostics.
            var drain=Task.Run(async()=>{try {while(await p.StandardError.ReadLineAsync(timeout.Token)!=null) { }}catch(OperationCanceledException){}},CancellationToken.None);
            await Send(new {id=1,method="initialize",@params=new {clientInfo=new {name="desktop_pet_monitor",version="0.1.0"}}});
            await Read(1);
            await Send(new {method="initialized",@params=new {}});
            await Send(new {id=2,method="account/rateLimits/read"});
            var result=await Read(2);return Parse(result);
            async Task Send(object obj) { await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(obj).AsMemory(),timeout.Token); await p.StandardInput.FlushAsync(timeout.Token); }
            async Task<JsonElement> Read(int id)
            {
                while(await p.StandardOutput.ReadLineAsync(timeout.Token) is string line)
                {
                    if(line.Length>1024*1024) throw new InvalidDataException("Response too large");
                    using var d=JsonDocument.Parse(line); var r=d.RootElement;
                    if(!r.TryGetProperty("id",out var rid)||!rid.TryGetInt32(out var n)||n!=id) continue;
                    if(r.TryGetProperty("error",out _)) throw new IOException("Codex quota unavailable; check CLI login/version");
                    return r.GetProperty("result").Clone();
                }
                throw new IOException("CLI disconnected");
            }
        }
        catch(Exception e) when(e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        { return new(ProviderId,DateTimeOffset.Now,"暂无数据 / Unavailable ("+e.GetType().Name+")",new Dictionary<string,MetricValue>()); }
        finally { timeout.Cancel(); if(p is not null) {if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync(CancellationToken.None);}p.Dispose();} }
    }
    public static AiUsageSnapshot Parse(JsonElement result)
    {
        var metrics=new Dictionary<string,MetricValue>();
        if(result.TryGetProperty("rateLimits",out var limits)) Add(limits,"codex");
        if(result.TryGetProperty("rateLimitsByLimitId",out var groups)&&groups.ValueKind==JsonValueKind.Object)
            foreach(var g in groups.EnumerateObject()) Add(g.Value,"codex."+g.Name);
        return new("codex",DateTimeOffset.Now,metrics.Count==0?"不支持 / Unsupported":"已连接 / Connected",metrics);
        void Add(JsonElement bucket,string prefix)
        {
            foreach(var name in new[]{"primary","secondary"})
                if(bucket.ValueKind==JsonValueKind.Object&&bucket.TryGetProperty(name,out var w)&&w.ValueKind==JsonValueKind.Object&&w.TryGetProperty("usedPercent",out var u)&&u.TryGetDouble(out var used)&&double.IsFinite(used)&&used>=0&&used<=100)
                {
                    DateTimeOffset? reset=null;
                    if(w.TryGetProperty("resetsAt",out var r)&&r.TryGetInt64(out var t)&&t>=0&&t<=253402300799)reset=DateTimeOffset.FromUnixTimeSeconds(t);
                    metrics[prefix+"."+name]=new(100-used,"% remaining",null,reset);
                }
        }
    }
}
public sealed class AntigravityUsageProvider : IAiUsageProvider
{
    public string ProviderId=>"antigravity";
    public Task<AiUsageSnapshot> GetUsageAsync(CancellationToken cancellationToken)=>Task.FromResult(new AiUsageSnapshot(ProviderId,DateTimeOffset.Now,"不支持：尚无已验证的官方额度接口 / Unsupported",new Dictionary<string,MetricValue>()));
}
