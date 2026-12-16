namespace DesktopPet.Core;

public enum PetState { Idle, Walk, Sleep, Thinking, Working, Happy, Warning, Interaction }
public sealed class AnimationSpec
{
    public string FrameDirectory { get; set; } = "";
    public double Fps { get; set; } = 8;
    public bool Loop { get; set; } = true;
    public double Speed { get; set; } = 1;
    public double Scale { get; set; } = 1;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public int Priority { get; set; } = 10;
    public List<string> Frames { get; set; } = [];
}
public sealed class PetManifest
{
    public int SchemaVersion { get; set; } = 2;
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ResourceVersion { get; set; } = "1.0";
    public string Name { get; set; } = "Pet";
    public string DefaultState { get; set; } = "Idle";
    public string FallbackState { get; set; } = "Idle";
    public double DefaultFps { get; set; } = 8;
    public double DefaultScale { get; set; } = 1;
    public double Width { get; set; } = 180;
    public double Height { get; set; } = 180;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public double AnchorX { get; set; } = .5;
    public double AnchorY { get; set; } = .5;
    public Dictionary<string, AnimationSpec> Actions { get; set; } = [];
}
public enum WidgetKind { Value, Percent, Progress, Sparkline, Countdown, Status, QuotaRing }
public sealed class WidgetConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Metric { get; set; } = "cpu";
    public string Name { get; set; } = "CPU";
    public WidgetKind Kind { get; set; } = WidgetKind.Percent;
    public bool Enabled { get; set; } = true;
    public double FontSize { get; set; } = 14;
    public double Width { get; set; } = 220;
    public double Height { get; set; } = 72;
    public string Color { get; set; } = "#7BD3CF";
    public string Format { get; set; } = "0.0";
    public int RefreshSeconds { get; set; } = 1;
    public QuotaRingMode RingMode { get; set; }
    public string? QuotaGroupId { get; set; }
    public bool ShowRemainingPercent { get; set; } = true;
    public bool ShowResetCountdown { get; set; } = true;
    public bool ShowProviderName { get; set; } = true;
    public bool ShowModelGroup { get; set; } = true;
    public double GaugeSize { get; set; } = 132;
    public double GaugeThickness { get; set; } = 9;
    public double WarningThreshold { get; set; } = 10;
    public override string ToString() => $"{Name} · {Metric} · {Kind}";
}
public sealed class RuleConfig
{
    public string Metric { get; set; } = "cpu";
    public double Threshold { get; set; } = 80;
    public bool Below { get; set; }
    public int DurationSeconds { get; set; } = 30;
    public int Priority { get; set; } = 10;
    public PetState State { get; set; } = PetState.Working;
    public bool Enabled { get; set; } = true;
}
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public string PetDirectory { get; set; } = "builtin:ryoma-echizen";
    public double Scale { get; set; } = 1;
    public double Opacity { get; set; } = 1;
    public double Speed { get; set; } = 1;
    public int Fps { get; set; } = 30;
    public int SleepAfterSeconds { get; set; } = 300;
    public bool AutoDock { get; set; } = true;
    public bool TaskbarMode { get; set; }
    public TaskbarAnchor TaskbarAnchor { get; set; }
    public string TaskbarScreen { get; set; } = "";
    List<TaskbarItem>? taskbarItems;
    public List<TaskbarItem> TaskbarItems
    {
        get=>taskbarItems??=TaskbarLayout.Defaults(ShowDownloadSpeed,ShowUploadSpeed,false);
        set=>taskbarItems=value;
    }
    public int TaskbarPositionPercent { get; set; } = 20;
    public string TaskbarAction { get; set; } = "Idle";
    public bool ShowDownloadSpeed { get; set; }
    public bool ShowUploadSpeed { get; set; }
    public bool RequestTrafficAccess { get; set; }
    public int DockAfterSeconds { get; set; } = 180;
    public DockEdge DockEdge { get; set; } = DockEdge.Bottom;
    public int DockPositionPercent { get; set; } = 85;
    public int DockSizePercent { get; set; } = 50;
    public int X { get; set; } = 120;
    public int Y { get; set; } = 120;
    public bool Topmost { get; set; } = true;
    public bool Locked { get; set; }
    public bool ClickThrough { get; set; }
    public bool PanelVisible { get; set; } = true;
    public bool PanelLeft { get; set; }
    public bool PanelOnHover { get; set; } = true;
    public bool PanelPinned { get; set; }
    public int PanelHideMilliseconds { get; set; } = 500;
    public int PanelWidth { get; set; } = 320;
    public bool CompactMode { get; set; }
    public bool LightTheme { get; set; }
    public string Language { get; set; } = "zh";
    public int SampleSeconds { get; set; } = 1;
    public string CodexPath { get; set; } = "codex";
    public bool CodexEnabled { get; set; }
    public bool AntigravityEnabled { get; set; }
    public string AntigravityPath { get; set; } = "agy";
    public bool RulesEnabled { get; set; } = true;
    public bool Sound { get; set; }
    public bool Notifications { get; set; } = true;
    public int QuietStart { get; set; } = 23;
    public int QuietEnd { get; set; } = 8;
    public List<WidgetConfig> Widgets { get; set; } = Defaults();
    public Dictionary<string,List<WidgetConfig>> Presets { get; set; } = [];
    public List<RuleConfig> Rules { get; set; } = [new(), new() { Metric="codex.primary", Threshold=10, Below=true, DurationSeconds=0, Priority=20, State=PetState.Warning }];
    public static List<WidgetConfig> Defaults() =>
    [
        new(), new() { Metric="memory", Name="Memory", Kind=WidgetKind.Progress },
        new() { Metric="codex.quota", Name="Codex", Kind=WidgetKind.QuotaRing, Width=380 },
        new() { Metric="antigravity.quota", Name="Antigravity", Kind=WidgetKind.QuotaRing, Width=380 },
        new() { Metric="clock", Name="Time", Kind=WidgetKind.Status },
    ];
}
public sealed record MetricValue(double? Value, string Unit = "", string? Status = null, DateTimeOffset? ResetAt = null);
public sealed record AiUsageSnapshot(string ProviderId, DateTimeOffset UpdatedAt, string Status, IReadOnlyDictionary<string,MetricValue> Metrics)
{
    public IReadOnlyList<QuotaWindow> Windows { get; init; } = [];
    public QuotaStatus QueryStatus { get; init; } = QuotaStatus.NotFetched;
}
public interface IAiUsageProvider
{
    string ProviderId { get; }
    Task<AiUsageSnapshot> GetUsageAsync(CancellationToken cancellationToken);
}
public interface ISystemMetrics { Task<IReadOnlyDictionary<string,MetricValue>> SampleAsync(CancellationToken token); }
public sealed class RuleEngine
{
    private readonly Dictionary<RuleConfig,DateTimeOffset> since = [];
    private readonly HashSet<RuleConfig> notified = [];
    public void Reset(){since.Clear();notified.Clear();}
    public void Remove(RuleConfig rule){since.Remove(rule);notified.Remove(rule);}
    public (PetState State, bool Notify) Evaluate(IEnumerable<RuleConfig> rules, IReadOnlyDictionary<string,MetricValue> metrics, DateTimeOffset now)
    {
        RuleConfig? winner=null;
        foreach(var r in rules)
        {
            var active=r.Enabled && metrics.TryGetValue(r.Metric,out var v) && v.Value is double n && double.IsFinite(n) && (r.Below?n<r.Threshold:n>r.Threshold);
            if(!active) { since.Remove(r); notified.Remove(r); continue; }
            if(!since.ContainsKey(r)) since[r]=now;
            if((now-since[r]).TotalSeconds>=r.DurationSeconds && (winner is null || r.Priority>winner.Priority)) winner=r;
        }
        return winner is null ? (PetState.Idle,false) : (winner.State,notified.Add(winner));
    }
    public static bool IsQuiet(int hour,int start,int end) => start==end?false:start<end?hour>=start&&hour<end:hour>=start||hour<end;
}
