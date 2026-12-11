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
    public Dictionary<string,MetricValue> Metrics {get;}=[];
    public Dictionary<string,Queue<double>> History {get;}=[];
    readonly ISystemMetrics sampler;
    readonly CancellationTokenSource stop=new();
    readonly RuleEngine rules=new();
    readonly SemaphoreSlim aiGate=new(1,1);
    public event Action? Updated;
    public event Action<PetState,bool>? StateChanged;
    public string AiStatus {get;private set;}="未配置 / Not configured";
    public string[] MetricIds=>new[]{"cpu","memory","memory.used","memory.total","network.up","network.down","clock","gpu","cpu.temp","gpu.temp","codex.primary","codex.secondary","antigravity.status"}.Concat(Metrics.Keys).Distinct().ToArray();
    public MonitorViewModel(SettingsStore store,PetLibrary library,ISystemMetrics sampler)
    {Store=store;Library=library;this.sampler=sampler;Settings=store.Load();}
    public void Start(){ _=Task.Run(SampleLoop);_=Task.Run(AiLoop); }
    async Task SampleLoop()
    {
        try
        {
            while(!stop.IsCancellationRequested)
            {
                var values=await sampler.SampleAsync(stop.Token);
                await Dispatcher.UIThread.InvokeAsync(()=>{
                    foreach(var (key,value) in values) {Metrics[key]=value;if(value.Value is double n){if(!History.TryGetValue(key,out var q))History[key]=q=new();q.Enqueue(n);while(q.Count>60)q.Dequeue();}}
                    if(Settings.RulesEnabled){var r=rules.Evaluate(Settings.Rules,Metrics,DateTimeOffset.Now);StateChanged?.Invoke(r.State,r.Notify);}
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
            var snapshot=Settings.CodexEnabled?await new CodexUsageProvider(()=>Settings.CodexPath).GetUsageAsync(stop.Token):new AiUsageSnapshot("codex",DateTimeOffset.Now,"未配置 / Not configured",new Dictionary<string,MetricValue>());
            await Dispatcher.UIThread.InvokeAsync(()=>{
                foreach(var key in Metrics.Keys.Where(k=>k.StartsWith("codex.")).ToArray())Metrics.Remove(key);
                foreach(var pair in snapshot.Metrics)Metrics[pair.Key]=pair.Value;
                Metrics["antigravity.status"]=new(null,"","不支持 / Unsupported");
                AiStatus=$"{snapshot.Status} · {snapshot.UpdatedAt:HH:mm:ss}";Updated?.Invoke();
            });
        }finally{aiGate.Release();}
    }
    public void Save(){Store.Save(Settings);OnPropertyChanged(nameof(Settings));Updated?.Invoke();}
    public void Dispose(){stop.Cancel();}
}
