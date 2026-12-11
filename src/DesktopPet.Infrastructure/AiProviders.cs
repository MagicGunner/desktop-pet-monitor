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
        Task? errorDrain=null;
        try
        {
            var si=new ProcessStartInfo(executable()){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};si.ArgumentList.Add("app-server");
            p=Process.Start(si)??throw new IOException("Start failed");
            // Drain stderr without retaining credentials or server diagnostics.
            errorDrain=DrainError(p, timeout.Token);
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
                    if(r.TryGetProperty("error",out var error))
                    {
                        var message=QuotaJson.String(error,"message");
                        if(QuotaJson.IsLoginError(message))throw new UnauthorizedAccessException();
                        throw new IOException("Codex quota request failed");
                    }
                    return r.GetProperty("result").Clone();
                }
                throw new IOException("CLI disconnected");
            }
        }
        catch(Exception e) when(e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        { return QuotaJson.Failure(ProviderId,e); }
        finally
        {
            timeout.Cancel();
            if(p is not null)
            {
                try
                {
                    await ProcessRunner.StopAsync(p);
                    if(errorDrain is not null)await errorDrain;
                }
                finally { p.Dispose(); }
            }
        }
    }
    static async Task DrainError(Process process, CancellationToken token)
    {
        try { var buffer=new char[2048];while(await process.StandardError.ReadAsync(buffer,token)>0) { } }
        catch(Exception e) when(e is OperationCanceledException or IOException or ObjectDisposedException) { }
    }
    public static AiUsageSnapshot Parse(JsonElement result)
    {
        var now=DateTimeOffset.UtcNow;
        var metrics=new Dictionary<string,MetricValue>(StringComparer.Ordinal);
        var buckets=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        QuotaJson.Try(result,"rateLimits",out var limits);
        var defaultGroup=QuotaJson.String(limits,"limitId")??"codex";
        if(limits.ValueKind==JsonValueKind.Object)buckets[defaultGroup]=limits;
        if(QuotaJson.Try(result,"rateLimitsByLimitId",out var groups)&&groups.ValueKind==JsonValueKind.Object)
            foreach(var group in groups.EnumerateObject())
                if(group.Value.ValueKind==JsonValueKind.Object)buckets[group.Name]=group.Value;
        var windows=new List<QuotaWindow>();
        foreach(var (group,bucket) in buckets)
        {
            var groupName=QuotaJson.String(bucket,"limitName")??group;
            foreach(var name in new[]{"primary","secondary"})
            {
                if(!QuotaJson.Try(bucket,name,out var w)||w.ValueKind!=JsonValueKind.Object)continue;
                var duration=QuotaJson.Integer(w,"windowDurationMins");
                var used=QuotaJson.Percent(w,"usedPercent",100);
                var remaining=used is double n ? 100-n : (double?)null;
                DateTimeOffset? reset=null;
                if(QuotaJson.Try(w,"resetsAt",out var r)&&r.ValueKind==JsonValueKind.Number&&r.TryGetInt64(out var t)&&t is >=0 and <=253402300799)
                    reset=DateTimeOffset.FromUnixTimeSeconds(t);
                var label=duration switch {300=>"5h",10080=>"Weekly",43200=>"Monthly",>0=>duration+" min",_=>name};
                windows.Add(new("codex",group,groupName,name,label,duration,remaining,reset,now,
                    remaining.HasValue?QuotaStatus.Available:QuotaStatus.Failed));
                if(remaining is null)continue;
                var metric=new MetricValue(remaining,"% remaining",null,reset);
                if(group==defaultGroup&&limits.ValueKind==JsonValueKind.Object)metrics["codex."+name]=metric;
                if(group!=defaultGroup||groups.ValueKind==JsonValueKind.Object)metrics[$"codex.{group}.{name}"]=metric;
            }
        }
        return QuotaJson.Snapshot("codex",now,windows,metrics);
    }
}
public sealed class AntigravityUsageProvider(Func<string> executable) : IAiUsageProvider
{
    public string ProviderId=>"antigravity";
    public async Task<AiUsageSnapshot> GetUsageAsync(CancellationToken cancellationToken)
    {
        try {var output=await ProcessRunner.ReadAsync(executable(),["usage","--json"],cancellationToken);using var json=JsonDocument.Parse(output);return Parse(json.RootElement);}
        catch(Exception e) when(e is not OperationCanceledException||!cancellationToken.IsCancellationRequested){return QuotaJson.Failure(ProviderId,e);}
    }
    public static AiUsageSnapshot Parse(JsonElement root)
    {
        var now=DateTimeOffset.UtcNow;
        var metrics=new Dictionary<string,MetricValue>();
        var windows=new List<QuotaWindow>();
        if(QuotaJson.String(root,"status")!="SUCCESS"||!QuotaJson.Try(root,"command",out var command)||
           !QuotaJson.Try(command,"data",out var data)||!QuotaJson.Try(data,"groups",out var groups)||groups.ValueKind!=JsonValueKind.Array)
        {
            var login=QuotaJson.IsLoginError(QuotaJson.String(root,"message"))||
                (QuotaJson.Try(root,"error",out var error)&&QuotaJson.IsLoginError(QuotaJson.String(error,"message")));
            return login?QuotaJson.Failure("antigravity",new UnauthorizedAccessException()):
                QuotaJson.Snapshot("antigravity",now,windows,metrics);
        }
        var groupKeys=new HashSet<string>(StringComparer.Ordinal);
        var ambiguousAliases=new HashSet<string>(StringComparer.Ordinal);
        foreach(var group in groups.EnumerateArray())
        {
            if(!QuotaJson.Try(group,"buckets",out var buckets)||buckets.ValueKind!=JsonValueKind.Array)continue;
            var groupName=QuotaJson.String(group,"name")??"Model group";
            var baseId=QuotaJson.String(group,"id")??groupName;
            var groupId=baseId;
            for(var copy=2;!groupKeys.Add(groupId);copy++)groupId=baseId+" ("+copy+")";
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var bucket in buckets.EnumerateArray())
            {
                if(QuotaJson.String(bucket,"id") is not {} id||!seen.Add(id))continue;
                var remaining=QuotaJson.Percent(bucket,"remaining_fraction",1)*100;
                var window=QuotaJson.String(bucket,"window");
                var duration=window?.ToLowerInvariant() switch
                {
                    "5h"=>300, "weekly"=>10080, "monthly"=>43200,
                    null when id.EndsWith("-5h",StringComparison.OrdinalIgnoreCase)=>300,
                    null when id.EndsWith("-weekly",StringComparison.OrdinalIgnoreCase)=>10080,
                    _=>(int?)null,
                };
                var label=duration switch {300=>"5h",10080=>"Weekly",43200=>"Monthly",_=>window??QuotaJson.String(bucket,"name")??id};
                DateTimeOffset? reset=null;
                if(DateTimeOffset.TryParse(QuotaJson.String(bucket,"reset_time"),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var parsed))
                    reset=parsed;
                windows.Add(new("antigravity",groupId,groupName,id,label,duration,remaining,reset,now,
                    remaining.HasValue?QuotaStatus.Available:QuotaStatus.Failed));
                if(remaining is null)continue;
                var alias="antigravity."+id;
                if(!ambiguousAliases.Contains(alias)&&!metrics.TryAdd(alias,new(remaining,"% remaining",null,reset)))
                {
                    metrics.Remove(alias);
                    ambiguousAliases.Add(alias);
                }
            }
        }
        return QuotaJson.Snapshot("antigravity",now,windows,metrics);
    }
}

static class QuotaJson
{
    public static bool Try(JsonElement element,string key,out JsonElement value)
    {
        value=default;
        return element.ValueKind==JsonValueKind.Object&&element.TryGetProperty(key,out value);
    }
    public static string? String(JsonElement element,string key) =>
        Try(element,key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
    public static int? Integer(JsonElement element,string key) =>
        Try(element,key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n>0?n:null;
    public static double? Percent(JsonElement element,string key,double max) =>
        Try(element,key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetDouble(out var n)&&n>=0&&n<=max?n:null;
    public static bool IsLoginError(string? message) => message is not null &&
        (message.Contains("not logged in",StringComparison.OrdinalIgnoreCase)||
         message.Contains("authentication required",StringComparison.OrdinalIgnoreCase)||
         message.Contains("requires authentication",StringComparison.OrdinalIgnoreCase)||
         message.Contains("unauthorized",StringComparison.OrdinalIgnoreCase));
    public static AiUsageSnapshot Failure(string provider,Exception e) =>
        new(provider,DateTimeOffset.UtcNow,e is UnauthorizedAccessException?"需要登录 / Login required":"暂无数据 / Unavailable ("+e.GetType().Name+")",
            new Dictionary<string,MetricValue>())
        {QueryStatus=e is UnauthorizedAccessException?QuotaStatus.LoginRequired:QuotaStatus.Failed};
    public static AiUsageSnapshot Snapshot(string provider,DateTimeOffset now,List<QuotaWindow> windows,Dictionary<string,MetricValue> metrics)
    {
        var status=windows.Any(w=>w.HasValue)?QuotaStatus.Available:windows.Count==0?QuotaStatus.Unsupported:QuotaStatus.Failed;
        return new(provider,now,status switch
        {
            QuotaStatus.Available=>"已连接 / Connected",
            QuotaStatus.Unsupported=>"不支持此响应 / Unsupported response",
            _=>"暂无数据 / Unavailable",
        },metrics){Windows=windows,QueryStatus=status};
    }
}
