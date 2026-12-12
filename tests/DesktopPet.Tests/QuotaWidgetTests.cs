using DesktopPet.App;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;

public class QuotaWidgetTests
{
    static WidgetConfig Item(string metric, WidgetKind kind=WidgetKind.Percent) =>
        new(){Metric=metric,Name=metric,Kind=kind};

    [Fact]
    public void OldNumericDashboardShowsTwoGaugesAndKeepsOriginalRows()
    {
        var s=new AppSettings {Widgets=[
            Item("cpu"),Item("memory",WidgetKind.Progress),Item("codex.primary"),
            Item("codex.primary",WidgetKind.Value),Item("antigravity.gemini-5h"),
            Item("antigravity.gemini-weekly",WidgetKind.Progress)]};
        SettingsStore.Normalize(s);
        SettingsStore.Normalize(s);
        Assert.Equal(6,s.Widgets.Count);
        var cards=QuotaWidgets.Visible(s.Widgets).ToArray();
        Assert.Equal(new[]{"cpu","memory","Codex","Antigravity"},cards.Select(QuotaWidgets.Title));
        Assert.Equal(WidgetKind.Percent,cards[0].Kind);
        Assert.Equal(WidgetKind.Progress,cards[1].Kind);
        Assert.All(cards.Skip(2),w=>Assert.Equal(WidgetKind.QuotaRing,w.Kind));
        s.Widgets[2].Enabled=false;
        Assert.Same(s.Widgets[3],QuotaWidgets.Visible(s.Widgets).ElementAt(2));
    }

    [Fact]
    public void FiltersAndNonQuotaWidgetsStayDistinct()
    {
        var s=new AppSettings {Widgets=[Item("antigravity.status",WidgetKind.Status),
            Item("codex.primary",WidgetKind.Countdown),Item("antigravity.gemini-5h"),
            Item("antigravity.3p-5h"),Item("antigravity.3p-weekly")]};
        SettingsStore.Normalize(s);
        Assert.Equal(WidgetKind.Status,s.Widgets[0].Kind);
        Assert.Equal(WidgetKind.Countdown,s.Widgets[1].Kind);
        Assert.Equal(4,QuotaWidgets.Visible(s.Widgets).Count());
        var all=Item("antigravity.quota",WidgetKind.QuotaRing);
        s.Widgets.Add(all);
        Assert.Equal(3,QuotaWidgets.Visible(s.Widgets).Count());
        Assert.Same(all,QuotaWidgets.Visible(s.Widgets).Last());
        all.Enabled=false;
        Assert.Equal(4,QuotaWidgets.Visible(s.Widgets).Count());
    }

    [Fact]
    public void MissingShortWindowKeepsOnlyMatchingWeeklyGroup()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var store=new SettingsStore(root.FullName);
            var settings=new AppSettings{AntigravityEnabled=true};
            using var vm=new MonitorViewModel(store,new PetLibrary(store),new SystemMetrics(),settings,[]);
            var now=DateTimeOffset.UtcNow;
            vm.AiSnapshots["antigravity"]=new("antigravity",now,"OK",new Dictionary<string,MetricValue>())
            {
                QueryStatus=QuotaStatus.Available,
                Windows=[
                    new("antigravity","other","Other","3p-5h","5h",300,10,null,now,QuotaStatus.Available),
                    new("antigravity","g","Gemini","gemini-weekly","Weekly",10080,40,null,now,QuotaStatus.Available)]
            };
            var widget=Item("antigravity.gemini-5h");
            Assert.Equal("g",Assert.Single(vm.QuotaWindows(widget,now)).GroupId);
            widget.QuotaGroupId="other";
            Assert.Equal("other",Assert.Single(vm.QuotaWindows(widget,now)).GroupId);
            Assert.Empty(vm.QuotaWindows(Item("antigravity.unknown-5h"),now));
        }
        finally{root.Delete(true);}
    }
}
