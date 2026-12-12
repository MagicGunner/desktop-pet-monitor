using System.Text.Json;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using DesktopPet.App;
using Xunit;

namespace DesktopPet.Tests;

public sealed class QuotaTests
{
    static readonly DateTimeOffset Now = new(2026,12,11,12,0,0,TimeSpan.Zero);
    static QuotaWindow Slot(int minutes, double? remaining) =>
        new("codex","codex","Codex",minutes.ToString(),minutes==300?"5h":"Weekly",minutes,remaining,
            Now.AddMinutes(1),Now,remaining.HasValue?QuotaStatus.Available:QuotaStatus.Failed);

    [Fact]
    public void SegmentsUseTheirOwnArcLengthsCenteredAtTopAndBottom()
    {
        var arcs=QuotaRing.Select([Slot(10080,40),Slot(300,60)],QuotaRingMode.Auto);
        Assert.Collection(arcs,
            a=>{Assert.Equal(-150,a.Start);Assert.Equal(120,a.Span);Assert.Equal(72,a.Fill);},
            a=>{Assert.Equal(-30,a.Start);Assert.Equal(240,a.Span);Assert.Equal(96,a.Fill);});
        Assert.Equal(-126,arcs[0].FillStart(arcs[0].Fill));
        Assert.Equal(42,arcs[1].FillStart(arcs[1].Fill));
        foreach (var sweep in new[]{0d, .72, 12, 60, 100, 120})
        {
            Assert.Equal(-90,arcs[0].FillStart(sweep)+sweep/2,8);
            Assert.Equal(90,arcs[1].FillStart(sweep*2)+sweep,8);
        }
    }

    [Theory]
    [InlineData(300)]
    [InlineData(10080)]
    [InlineData(43200)]
    public void AnySingleValidWindowFillsA360DegreeTrack(int duration)
    {
        var arc=Assert.Single(QuotaRing.Select([Slot(duration,50)],QuotaRingMode.SegmentedRing));
        Assert.Equal(360,arc.Span);
        Assert.Equal(180,arc.Fill);
        Assert.Equal(-90,arc.FillStart(arc.Fill)+arc.Fill/2);
    }

    [Fact]
    public void ZeroIsAValidWindowButAnUnavailableWindowDoesNotCreateASegment()
    {
        var zero=Slot(300,0);
        var unavailable=Slot(300,null);
        var week=Slot(10080,40);
        var pair=QuotaRing.Select([zero,week],QuotaRingMode.Auto);
        Assert.Equal(2,pair.Count);
        Assert.True(pair[0].Window.HasValue);
        Assert.Equal(0,pair[0].Fill);
        Assert.False(unavailable.HasValue);
        Assert.Equal(week,Assert.Single(QuotaRing.Select([unavailable,week],QuotaRingMode.Auto)).Window);
        Assert.Equal(360,Assert.Single(QuotaRing.Select([zero,week],QuotaRingMode.FullRing)).Span);
    }

    [Fact]
    public void FailureCachesOnlyRealValuesKeepsTimestampAndCountsDown()
    {
        var original=Slot(300,60);
        var freshWeek=Slot(10080,40) with {UpdatedAt=Now.AddSeconds(10)};
        var windows=QuotaCache.Merge([original],[Slot(300,null),freshWeek],QuotaStatus.Available);
        Assert.Equal(original with {Status=QuotaStatus.Stale},windows[0]);
        Assert.Equal(freshWeek,windows[1]);
        Assert.Equal("0.00:00:50",windows[0].Countdown(Now.AddSeconds(10)));
        Assert.Equal("—",windows[0].Countdown(Now.AddMinutes(2)));
        Assert.Equal(freshWeek,Assert.Single(QuotaRing.Select(windows,QuotaRingMode.Auto)).Window);
        Assert.Equal(QuotaStatus.Stale,freshWeek.At(Now.AddMinutes(2),TimeSpan.FromMinutes(5)).Status);
        Assert.All(QuotaCache.Merge(windows,[],QuotaStatus.LoginRequired),w=>Assert.Equal(QuotaStatus.Stale,w.Status));
        Assert.Empty(QuotaCache.Merge(windows,[],QuotaStatus.Disabled));
    }

    [Fact]
    public void CodexUsesReportedDurationsAndDoesNotDuplicateTheLegacyGroup()
    {
        using var json=JsonDocument.Parse("""
        {"rateLimits":{"limitId":"codex","primary":{"usedPercent":40,"windowDurationMins":300}},
         "rateLimitsByLimitId":{
           "codex":{"limitId":"codex","primary":{"usedPercent":40,"windowDurationMins":300},"secondary":{"usedPercent":60,"windowDurationMins":10080}},
           "other":{"limitId":"other","limitName":"Other","primary":{"usedPercent":100},"secondary":null}}}
        """);
        var snapshot=CodexUsageProvider.Parse(json.RootElement);
        Assert.Equal(3,snapshot.Windows.Count);
        Assert.Equal(2,snapshot.Windows.Count(w=>w.GroupId=="codex"));
        var other=Assert.Single(snapshot.Windows,w=>w.GroupId=="other");
        Assert.Null(other.DurationMinutes);
        Assert.Equal("primary",other.Label);
        Assert.Equal(0,other.RemainingPercent);
        Assert.Equal(60,snapshot.Metrics["codex.primary"].Value);
    }

    [Fact]
    public void AntigravityPreservesRealSchemaGroupsAndMissingFields()
    {
        // Shape observed in agy 1.5.29. Percentages and dates here are test values.
        using var json=JsonDocument.Parse("""
        {"status":"SUCCESS","command":{"data":{"groups":[
           {"name":"Gemini Models","buckets":[
             {"id":"gemini-weekly","name":"Weekly","window":"weekly","remaining_fraction":0.4,"reset_time":"2030-01-01T00:00:00Z"},
             {"id":"gemini-5h","name":"5h","window":"5h","remaining_fraction":0.6}]},
           {"name":"Claude and GPT models","buckets":[
             {"id":"3p-weekly","window":"weekly","remaining_fraction":0},
             {"id":"3p-5h","window":"5h","remaining_fraction":"unavailable"}]}]}}}
        """);
        var snapshot=AntigravityUsageProvider.Parse(json.RootElement);
        Assert.Equal(4,snapshot.Windows.Count);
        Assert.Equal(2,snapshot.Windows.Select(w=>w.GroupId).Distinct().Count());
        Assert.Equal(0,snapshot.Windows.Single(w=>w.WindowId=="3p-weekly").RemainingPercent);
        Assert.Null(snapshot.Windows.Single(w=>w.WindowId=="3p-5h").RemainingPercent);
        Assert.Equal(QuotaStatus.Available,snapshot.QueryStatus);
    }

    [Fact]
    public async Task OnlyManualRequestsQueryAndOverlappingClicksShareOneRequest()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPetQuota-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SettingsStore(directory);
            var provider=new WaitingProvider();
            using var vm=new MonitorViewModel(store,new PetLibrary(store),new SystemMetrics(),new AppSettings{CodexEnabled=true},[provider]);
            Assert.Empty(vm.QuotaWindows("codex",Now));
            Assert.Equal(0,provider.Calls);
            var first=vm.RefreshAi();
            var manual=vm.RefreshAi();
            Assert.Equal(1,provider.Calls);
            Assert.False(manual.IsCompleted);
            Assert.Contains("codex",vm.AiRefreshing);
            provider.Complete.SetResult(new("codex",Now,"Connected",new Dictionary<string,MetricValue>())
                {QueryStatus=QuotaStatus.Available,Windows=[Slot(300,60) with {ResetAt=Now.AddHours(1)}]});
            await Task.WhenAll(first,manual);
            Assert.Equal(QuotaStatus.Available,Assert.Single(vm.QuotaWindows("codex",Now.AddMinutes(30))).Status);
            Assert.Equal(QuotaStatus.Stale,Assert.Single(vm.QuotaWindows("codex",Now.AddHours(1))).Status);
            Assert.Equal(1,provider.Calls);
            Assert.Empty(vm.AiRefreshing);
            Assert.Equal(60,Assert.Single(vm.AiSnapshots["codex"].Windows).RemainingPercent);
            await vm.RefreshAi();
            Assert.Equal(2,provider.Calls);
            vm.Settings.CodexEnabled=false;
            await vm.RefreshAi();
            Assert.Equal(2,provider.Calls);
            Assert.Empty(vm.AiSnapshots);
        }
        finally {if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }

    [Fact]
    public void LegacyPollingPreferencesAreIgnoredAndRemovedOnSave()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var store=new SettingsStore(root.FullName);
            var path=Path.Combine(root.FullName,"settings.json");
            File.WriteAllText(path,"""{"RefreshAiInBackground":true,"AiSeconds":30,"CodexEnabled":true,"SampleSeconds":7}""");
            var settings=store.Load();
            Assert.True(settings.CodexEnabled);
            Assert.Equal(7,settings.SampleSeconds);
            store.Save(settings);
            var saved=File.ReadAllText(path);
            Assert.DoesNotContain("RefreshAiInBackground",saved);
            Assert.DoesNotContain("AiSeconds",saved);
        }
        finally{root.Delete(true);}
    }

    sealed class WaitingProvider : IAiUsageProvider
    {
        public string ProviderId=>"codex";
        public int Calls {get;private set;}
        public TaskCompletionSource<AiUsageSnapshot> Complete {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<AiUsageSnapshot> GetUsageAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Complete.Task.WaitAsync(cancellationToken);
        }
    }
}
