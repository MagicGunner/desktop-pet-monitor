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
    public PetEditorViewModel PetEditor {get;}
    public Dictionary<string,MetricValue> Metrics {get;}=[];
    public Dictionary<string,Queue<double>> History {get;}=[];
    public Dictionary<string,AiUsageSnapshot> AiSnapshots {get;}=[];
    public HashSet<string> AiRefreshing {get;}=[];
    readonly ISystemMetrics sampler;
    readonly IReadOnlyList<IAiUsageProvider> providers;
    readonly CancellationTokenSource stop=new();
    readonly RuleEngine rules=new();
    readonly SemaphoreSlim aiGate=new(1,1);
    public event Action? Updated;
    public event Action<PetState,bool>? StateChanged;
    public string AiStatus {get;private set;}="未配置 / Not configured";
    public string AntigravityStatus {get;private set;}="未配置 / Not configured";
    public string[] MetricIds=>new[]{"cpu","memory","memory.used","memory.total","network.up","network.down","clock","gpu","cpu.temp","gpu.temp","codex.primary","codex.secondary","antigravity.status","antigravity.gemini-weekly","antigravity.gemini-5h","antigravity.3p-weekly","antigravity.3p-5h"}.Concat(Metrics.Keys).Distinct().ToArray();
    public MonitorViewModel(SettingsStore store,PetLibrary library,ISystemMetrics sampler,AppSettings settings,IEnumerable<IAiUsageProvider> providers)
    {Store=store;Library=library;this.sampler=sampler;Settings=settings;this.providers=providers.ToArray();PetEditor=new(this);}
    public void Start(){ _=Task.Run(SampleLoop);_=Task.Run(AiLoop); }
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
                    if(Settings.RulesEnabled){var r=rules.Evaluate(Settings.Rules,Metrics,DateTimeOffset.Now);StateChanged?.Invoke(r.State,r.Notify);}
                    else{rules.Reset();StateChanged?.Invoke(PetState.Idle,false);}
                    Updated?.Invoke();
                });
                await Task.Delay(TimeSpan.FromSeconds(Settings.SampleSeconds),stop.Token);
            }
        }
        catch(OperationCanceledException){} catch(Exception e){Store.Log("Sampler: "+e.GetType().Name);}
    }
    async Task AiLoop()
    {
        try {while(!stop.IsCancellationRequested){await RefreshAi();await Task.Delay(TimeSpan.FromSeconds(Settings.AiSeconds),stop.Token);}}catch(OperationCanceledException){}
    }
    public async Task RefreshAi()
    {
        if(!await aiGate.WaitAsync(0,stop.Token))return;
        try
        {
            foreach(var provider in providers)
            {
            await Dispatcher.UIThread.InvokeAsync(()=>{AiRefreshing.Add(provider.ProviderId);Updated?.Invoke();});
            AiUsageSnapshot snapshot;
            try { var disabled=provider.ProviderId=="codex"&&!Settings.CodexEnabled||provider.ProviderId=="antigravity"&&!Settings.AntigravityEnabled;snapshot=disabled?new(provider.ProviderId,DateTimeOffset.Now,"未配置 / Not configured",new Dictionary<string,MetricValue>()):await provider.GetUsageAsync(stop.Token); }
            catch(Exception e) when(e is not OperationCanceledException){snapshot=new(provider.ProviderId,DateTimeOffset.Now,"Unavailable",new Dictionary<string,MetricValue>());Store.Log(provider.ProviderId+": "+e.GetType().Name);}
            await Dispatcher.UIThread.InvokeAsync(()=>{
                AiRefreshing.Remove(provider.ProviderId);AiSnapshots[provider.ProviderId]=snapshot;
                foreach(var key in Metrics.Keys.Where(k=>k.StartsWith(provider.ProviderId+".")).ToArray())Metrics.Remove(key);
                foreach(var pair in snapshot.Metrics)Metrics[pair.Key]=pair.Value;
                Metrics[provider.ProviderId+".status"]=new(null,"",snapshot.Status);
                if(provider.ProviderId=="codex")AiStatus=$"{snapshot.Status} · {snapshot.UpdatedAt:HH:mm:ss}";
                if(provider.ProviderId=="antigravity")AntigravityStatus=$"{snapshot.Status} · {snapshot.UpdatedAt:HH:mm:ss}";Updated?.Invoke();
            });
            }
        }finally{aiGate.Release();}
    }
    public void Save(){Store.Save(Settings);OnPropertyChanged(nameof(Settings));Updated?.Invoke();}
    public void Dispose(){stop.Cancel();}
}
