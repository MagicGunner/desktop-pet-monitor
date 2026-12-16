using CommunityToolkit.Mvvm.ComponentModel;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using Avalonia.Threading;

namespace DesktopPet.App;
public sealed class MonitorViewModel : ObservableObject, IDisposable
{
    public SettingsStore Store {get;}
    public PetLibrary Library {get;}
    public AppSettings Settings {get;}
    public AssistantViewModel Assistant {get;}
    public PetEditorViewModel PetEditor {get;}
    public TrafficMonitor Traffic {get;}=new();
    public DateTimeOffset StartedAt { get; private set; }
    public Task EnableAppTrafficAsync()=>Traffic.EnableAsync(stop.Token);
    public string TrafficText(string id)=>Metrics.GetValueOrDefault(id)?.Value is double bytes ? TrafficBytes.Format(bytes) : "—";
    public string SpeedText(string id)=>Metrics.GetValueOrDefault(id)?.Value is double kib ? TrafficBytes.Format(kib*1024)+"/s" : "—";
    public string SpeedSummary(string separator)
    {
        var down=Settings.ShowDownloadSpeed?"↓ "+SpeedText("network.down"):"";
        var up=Settings.ShowUploadSpeed?"↑ "+SpeedText("network.up"):"";
        return down.Length>0&&up.Length>0?down+separator+up:down+up;
    }
    public Dictionary<string,MetricValue> Metrics {get;}=[];
    public Dictionary<string,Queue<double>> History {get;}=[];
    public Dictionary<string,AiUsageSnapshot> AiSnapshots {get;}=[];
    public HashSet<string> AiRefreshing {get;}=[];
    readonly ISystemMetrics sampler;
    readonly IReadOnlyList<IAiUsageProvider> providers;
    readonly CancellationTokenSource stop=new();
    readonly SemaphoreSlim sampleRequested=new(0,1);
    public event Action? TrafficRequested;
    public async Task RefreshTaskbar()
    {
        if(stop.IsCancellationRequested)return;
        if(sampleRequested.CurrentCount==0)sampleRequested.Release();
        TrafficRequested?.Invoke();
        await RefreshAi();
    }
    readonly RuleEngine rules=new();
    readonly Dictionary<string, Task> currentQueries = new();
    public event Action? Updated;
    public event Action<PetState,bool>? StateChanged;
    public string AiStatus {get;private set;}="未配置 / Not configured";
    public string AntigravityStatus {get;private set;}="未配置 / Not configured";
    public string[] MetricIds=>new[]{"cpu","memory","memory.used","memory.total","network.up","network.down","clock","gpu","cpu.temp","gpu.temp","codex.quota","antigravity.quota","codex.primary","codex.secondary","antigravity.status","antigravity.gemini-weekly","antigravity.gemini-5h","antigravity.3p-weekly","antigravity.3p-5h"}.Concat(Metrics.Keys).Distinct().ToArray();
    public MonitorViewModel(SettingsStore store,PetLibrary library,ISystemMetrics sampler,AppSettings settings,IEnumerable<IAiUsageProvider> providers,AssistantViewModel? assistant=null)
    {Store=store;Library=library;this.sampler=sampler;Settings=settings;this.providers=providers.ToArray();PetEditor=new(this);Assistant=assistant??new(store);Assistant.Changed+=RefreshAssistant;RefreshAssistant();}
    void RefreshAssistant()
    {
        foreach(var key in Metrics.Keys.Where(k=>k.StartsWith("mail.")).ToArray())Metrics.Remove(key);
        foreach(var pair in AssistantMetrics(Assistant.Data))Metrics[pair.Key]=pair.Value;
        Updated?.Invoke();
    }
    public static Dictionary<string,MetricValue> AssistantMetrics(AssistantData data)
    {
        Dictionary<string,MetricValue> values=[];
        int? total=0;
        foreach(var a in data.Accounts.Where(a=>a.Enabled))
        {
            var state=data.Mailboxes.GetValueOrDefault(a.Id);
            var count=state?.Status==Connection.Connected?state.Unread:null;
            total+=count;
            values["mail."+a.Id]=new(count);
        }
        values["mail.unread"]=new(data.Accounts.Any(a=>a.Enabled)?total:null);
        values["reminders.pending"]=new(data.History.Count(n=>n.Mail==null && n.Result==Resolution.Pending));
        values["reminders.next"]=new(null,ResetAt:ReminderScheduler.Earliest(data));
        return values;
    }
    public void Start()
    {
        StartedAt=DateTimeOffset.Now;
        Assistant.Start();
        _=Task.Run(SampleLoop);
        Traffic.Start(stop.Token,Settings.RequestTrafficAccess && !Environment.GetCommandLineArgs().Contains("--smoke-ui"));
    }
    async Task SampleLoop()
    {
        try
        {
            while(!stop.IsCancellationRequested)
            {
                IReadOnlyDictionary<string,MetricValue> values;
                try{values=await sampler.SampleAsync(stop.Token);}catch(Exception e) when(e is not OperationCanceledException){Store.Log("Sampler retry: "+e.GetType().Name);await Task.Delay(TimeSpan.FromSeconds(Settings.SampleSeconds),stop.Token);continue;}
                await Dispatcher.UIThread.InvokeAsync(()=>{
                    foreach(var (key,value) in values) {Metrics[key]=value;if(value.Value is double n){if(!History.TryGetValue(key,out var q))History[key]=q=new();q.Enqueue(n);while(q.Count>60)q.Dequeue();}}
                    if(Settings.RulesEnabled){var now=DateTimeOffset.UtcNow;var r=rules.Evaluate(Settings.Rules,Metrics,now);StateChanged?.Invoke(HasLowQuota(now)?PetState.Warning:r.State,r.Notify);}
                    else{rules.Reset();StateChanged?.Invoke(PetState.Idle,false);}
                    Updated?.Invoke();
                });
                await sampleRequested.WaitAsync(TimeSpan.FromSeconds(Settings.SampleSeconds),stop.Token);
            }
        }
        catch(OperationCanceledException){} catch(Exception e){Store.Log("Sampler: "+e.GetType().Name);}
    }
    public bool IsProviderEnabled(string id) => id switch
    {
        "codex" => Settings.CodexEnabled,
        "antigravity" => Settings.AntigravityEnabled,
        _ => true,
    };

    // Only explicit button clicks request quota. Startup and hover read the cache.
    public async Task RefreshAi()
    {
        if (stop.IsCancellationRequested) return;
        await Task.WhenAll(providers.Select(GetQuery));
    }

    Task GetQuery(IAiUsageProvider provider)
    {
        var id=provider.ProviderId;
        if(currentQueries.TryGetValue(id,out var running))return running;
        var completion=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        currentQueries.Add(id,completion.Task);
        _=RunAsync();
        return completion.Task;

        async Task RunAsync()
        {
            Exception? error = null;
            try { await RefreshProvider(provider); }
            catch (Exception e) { error = e; }

            // A caller may immediately refresh again as soon as its await resumes.
            currentQueries.Remove(id);
            if (error is null) completion.TrySetResult();
            else completion.TrySetException(error);
        }
    }

    async Task RefreshProvider(IAiUsageProvider provider)
    {
        var id = provider.ProviderId;
        // This entry point runs on the UI thread; claiming the slot precedes any await.
        if (!IsProviderEnabled(id))
        {
            if (AiSnapshots.Remove(id))
            {
                ReplaceMetrics(id, new Dictionary<string, MetricValue>(), "未配置 / Not configured");
                Updated?.Invoke();
            }
            return;
        }

        AiRefreshing.Add(id);
        try
        {
            Updated?.Invoke();
            AiUsageSnapshot snapshot;
            try { snapshot = await provider.GetUsageAsync(stop.Token); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception e)
            {
                Store.Log(id+": "+e.GetType().Name);
                snapshot = new(id, DateTimeOffset.UtcNow, "Unavailable",new Dictionary<string, MetricValue>())
                    { QueryStatus = QuotaStatus.Failed };
            }
            if (stop.IsCancellationRequested) return;
            if (!IsProviderEnabled(id))
            {
                AiSnapshots.Remove(id);
                ReplaceMetrics(id, new Dictionary<string, MetricValue>(), "未配置 / Not configured");
                return;
            }
            var previous = AiSnapshots.GetValueOrDefault(id);
            var windows = QuotaCache.Merge(previous?.Windows ?? [], snapshot.Windows, snapshot.QueryStatus);
            AiSnapshots[id] = snapshot with { Windows = windows };
            // Legacy metric IDs remain available for existing rules and widget layouts.
            // Cached quota is displayed in the dedicated gauge, with its stale state.
            ReplaceMetrics(id,snapshot.Metrics,snapshot.Status);
            if(id=="codex")AiStatus=$"{snapshot.Status} · {snapshot.UpdatedAt:HH:mm:ss}";
            if(id=="antigravity")AntigravityStatus=$"{snapshot.Status} · {snapshot.UpdatedAt:HH:mm:ss}";
        }
        finally
        {
            AiRefreshing.Remove(id);
            if(!stop.IsCancellationRequested)Updated?.Invoke();
        }
    }

    void ReplaceMetrics(string providerId,IReadOnlyDictionary<string,MetricValue> metrics,string status)
    {
        foreach(var key in Metrics.Keys.Where(k=>k.StartsWith(providerId+".",StringComparison.Ordinal)).ToArray())
            Metrics.Remove(key);
        foreach(var pair in metrics)Metrics[pair.Key]=pair.Value;
        Metrics[providerId+".status"]=new(null,"",status);
    }

    public IReadOnlyList<QuotaWindow> QuotaWindows(string providerId, DateTimeOffset now)
    {
        if (!IsProviderEnabled(providerId) || !AiSnapshots.TryGetValue(providerId,out var snapshot)) return [];
        // Manual samples remain visible until their actual reset. Never poll on expiry.
        return snapshot.Windows.Select(window=>window.At(now,TimeSpan.MaxValue)).ToArray();
    }

    public IReadOnlyList<QuotaWindow> QuotaWindows(WidgetConfig widget, DateTimeOffset now)
    {
        var id=widget.Metric.Split('.')[0];
        var windows=QuotaWindows(id,now);
        var group=widget.QuotaGroupId;
        if(group is null&&!widget.Metric.EndsWith(".quota",StringComparison.Ordinal))
        {
            var family=QuotaWidgets.Family(widget.Metric);
            group=windows.FirstOrDefault(window=>
                family==QuotaWidgets.Family($"{id}.{window.WindowId}") ||
                family==QuotaWidgets.Family($"{id}.{window.GroupId}.{window.WindowId}"))?.GroupId;
            if(group is null)return [];
        }
        return group is null?windows:windows.Where(w=>w.GroupId==group).ToArray();
    }

    bool HasLowQuota(DateTimeOffset now)
    {
        foreach(var widget in Settings.Widgets.Where(w=>w.Enabled&&w.Kind==WidgetKind.QuotaRing))
        {
            if(QuotaWindows(widget,now).Any(window=>window.Status==QuotaStatus.Available&&
               window.RemainingPercent is double percent&&percent<widget.WarningThreshold))return true;
        }
        return false;
    }

    public void RemoveRule(RuleConfig rule)
    {
        Settings.Rules.Remove(rule);
        rules.Remove(rule);
    }
    public void Save()
    {
        Store.Save(Settings);
        foreach(var provider in providers.Where(p=>!IsProviderEnabled(p.ProviderId)))
        {
            var id=provider.ProviderId;
            AiSnapshots.Remove(id);
            ReplaceMetrics(id,new Dictionary<string,MetricValue>(),"未配置 / Not configured");
        }
        OnPropertyChanged(nameof(Settings));
        Updated?.Invoke();
    }
    public void Dispose(){Assistant.Dispose();stop.Cancel();Traffic.WaitForShutdown();}
}
