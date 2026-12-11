using DesktopPet.Core;
using DesktopPet.Infrastructure;
using System.Text.Json;

namespace DesktopPet.Tests;
public sealed class BehaviorTests : IDisposable
{
    readonly string root=Path.Combine(Path.GetTempPath(),"DesktopPetTests-"+Guid.NewGuid());
    [Fact] public void SettingsRoundTripPreservesWidgetsAndPresets()
    {
        var store=new SettingsStore(root);var s=new AppSettings{Scale=1.7,X=-800,PanelVisible=false,PanelPinned=true,PanelHideMilliseconds=720};
        s.Widgets.Reverse();s.Widgets[0].Name="Custom";
        var ring=s.Widgets.First(w=>w.Kind==WidgetKind.QuotaRing);
        ring.RingMode=QuotaRingMode.FullRing;ring.GaugeSize=144;ring.WarningThreshold=17;ring.ShowModelGroup=false;
        s.Presets["A"]=s.Widgets;store.Save(s);
        var restored=store.Load();Assert.Equal(-800,restored.X);Assert.Equal("Custom",restored.Widgets[0].Name);Assert.False(restored.PanelVisible);
        Assert.True(restored.PanelPinned);Assert.Equal(720,restored.PanelHideMilliseconds);
        Assert.Equal(s.Widgets.Select(w=>w.Id),restored.Presets["A"].Select(w=>w.Id));
        var saved=restored.Presets["A"].First(w=>w.Id==ring.Id);
        Assert.Equal(QuotaRingMode.FullRing,saved.RingMode);Assert.Equal(144,saved.GaugeSize);
        Assert.Equal(17,saved.WarningThreshold);Assert.False(saved.ShowModelGroup);
    }
    [Fact] public void CorruptSettingsPreservedAndDefaultsLoaded(){var s=new SettingsStore(root);File.WriteAllText(Path.Combine(root,"settings.json"),"{bad");Assert.NotEmpty(s.Load().Widgets);Assert.True(File.Exists(Path.Combine(root,"settings.json.invalid")));}
    [Theory][InlineData("../secret.png")][InlineData("/outside.png")]
    public void PetRejectsPathEscape(string path){Assert.Throws<InvalidDataException>(()=>PetLibrary.SafePath(root,path));}
    [Fact] public void ImportCopiesResourcesWithoutDependingOnOriginal()
    {
        var store=new SettingsStore(root);var source=Path.Combine(root,"source");Directory.CreateDirectory(source);
        using(var bitmap=new SkiaSharp.SKBitmap(2,2)){bitmap.Erase(SkiaSharp.SKColors.Transparent);using var image=SkiaSharp.SKImage.FromBitmap(bitmap);using var bytes=image.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);File.WriteAllBytes(Path.Combine(source,"a.png"),bytes.ToArray());}
        var dest=new PetLibrary(store).Import(source);File.Delete(Path.Combine(source,"a.png"));var imported=PetLibrary.Read(dest);Assert.Contains("Idle",imported.Actions.Keys);Assert.True(File.Exists(Path.Combine(dest,imported.Actions["Idle"].Frames[0])));
    }
    [Fact] public void RuleRequiresDurationDeduplicatesAndResetsOnMissingData()
    {
        var rule=new RuleConfig();var engine=new RuleEngine();var t=DateTimeOffset.UtcNow;var metrics=new Dictionary<string,MetricValue>{{"cpu",new(90)}};
        Assert.Equal(PetState.Idle,engine.Evaluate([rule],metrics,t).State);Assert.True(engine.Evaluate([rule],metrics,t.AddSeconds(30)).Notify);Assert.False(engine.Evaluate([rule],metrics,t.AddSeconds(31)).Notify);
        engine.Evaluate([rule],new Dictionary<string,MetricValue>(),t.AddSeconds(32));Assert.Equal(PetState.Idle,engine.Evaluate([rule],metrics,t.AddSeconds(33)).State);
    }
    [Fact] public void HigherPriorityQuotaRuleWins(){var e=new RuleEngine();var result=e.Evaluate([new(){DurationSeconds=0},new(){Metric="quota",Below=true,Threshold=10,DurationSeconds=0,Priority=20,State=PetState.Warning}],new Dictionary<string,MetricValue>{{"cpu",new(90)},{"quota",new(5)}},DateTimeOffset.Now);Assert.Equal(PetState.Warning,result.State);}
    [Theory][InlineData(23,true)][InlineData(7,true)][InlineData(12,false)] public void QuietHoursCrossMidnight(int hour,bool expected)=>Assert.Equal(expected,RuleEngine.IsQuiet(hour,23,8));
    [Fact] public void QuotaParsingSeparatesRemainingAndReset()
    {
        using var json=JsonDocument.Parse("{\"rateLimits\":{\"primary\":{\"usedPercent\":27,\"resetsAt\":1800000000},\"secondary\":null}}");var result=CodexUsageProvider.Parse(json.RootElement);Assert.Equal(73,result.Metrics["codex.primary"].Value);Assert.NotNull(result.Metrics["codex.primary"].ResetAt);Assert.DoesNotContain("codex.secondary",result.Metrics.Keys);
    }
    [Fact] public async Task MissingCliReturnsUnavailableRatherThanInventedQuota(){var result=await new CodexUsageProvider(()=>"nonexistent-desktop-pet-cli").GetUsageAsync(CancellationToken.None);Assert.Empty(result.Metrics);Assert.Contains("Unavailable",result.Status);}
    [Fact] public void AntigravityParsesModelGroupsAndPreservesActualZero()
    {
        using var json=JsonDocument.Parse("""{"status":"SUCCESS","usage":{"total_tokens":999},"command":{"data":{"groups":[{"name":"Gemini Models","buckets":[{"id":"gemini-weekly","remaining_fraction":0,"reset_time":"2030-01-01T00:00:00Z"},{"id":"gemini-5h","remaining_fraction":0.6}]},{"name":"Other","buckets":[{"id":"3p-5h","remaining_fraction":0.4}]}]}}}""");
        var result=AntigravityUsageProvider.Parse(json.RootElement);Assert.Equal(3,result.Metrics.Count);Assert.Equal(0,result.Metrics["antigravity.gemini-weekly"].Value);Assert.Equal(60,result.Metrics["antigravity.gemini-5h"].Value);Assert.NotNull(result.Metrics["antigravity.gemini-weekly"].ResetAt);
    }
    [Fact] public void AntigravityRejectsUnknownSchema(){using var json=JsonDocument.Parse("{\"remaining\":99}");Assert.Empty(AntigravityUsageProvider.Parse(json.RootElement).Metrics);}
    [Fact] public void DuplicateWidgetIdsAreRepaired(){var s=new AppSettings();s.Widgets[1].Id=s.Widgets[0].Id;SettingsStore.Normalize(s);Assert.Equal(s.Widgets.Count,s.Widgets.Select(w=>w.Id).Distinct().Count());}
    [Fact] public async Task RealSystemSamplingHasSensibleMemoryAndCpu()
    {
        if(!OperatingSystem.IsWindows()&&!OperatingSystem.IsMacOS())return;
        var sampler=new SystemMetrics();await sampler.SampleAsync(CancellationToken.None);await Task.Delay(250);var result=await sampler.SampleAsync(CancellationToken.None);
        Assert.InRange(result["memory"].Value!.Value,0,100);Assert.InRange(result["cpu"].Value!.Value,0,100);Assert.True(result["memory.total"].Value>0);Assert.Null(result["gpu"].Value);
    }
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
}
