using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;

public sealed class TaskbarTests:IDisposable
{
    readonly DirectoryInfo folder=Directory.CreateTempSubdirectory("taskbar-test-");
    public void Dispose()=>folder.Delete(true);

    [Theory]
    [InlineData(TaskbarAnchor.Start,28,0)]
    [InlineData(TaskbarAnchor.Center,80,50)]
    [InlineData(TaskbarAnchor.End,10,100)]
    [InlineData(TaskbarAnchor.Custom,36,36)]
    [InlineData(TaskbarAnchor.Custom,-18,0)]
    [InlineData(TaskbarAnchor.Custom,304,100)]
    public void AnchorPosition(TaskbarAnchor anchor,int custom,int expected)
        =>Assert.Equal(expected,TaskbarLayout.Position(anchor,custom));

    [Fact] public void V07MigrationCopiesRatesOnce()
    {
        var store=new SettingsStore(folder.FullName);
        File.WriteAllText(Path.Combine(folder.FullName,"settings.json"),
            """{"ShowDownloadSpeed":true,"ShowUploadSpeed":false,"TaskbarMode":true,"TaskbarPositionPercent":23}""");
        var settings=store.Load();
        Assert.Equal(TaskbarMetric.Download,Assert.Single(settings.TaskbarItems,i=>i.Enabled).Metric);
        Assert.Equal(TaskbarAnchor.Custom,settings.TaskbarAnchor);
        Assert.Equal(23,settings.TaskbarPositionPercent);
        settings.ShowDownloadSpeed=false;
        settings.ShowUploadSpeed=true;
        store.Save(settings);
        Assert.Equal(TaskbarMetric.Download,Assert.Single(store.Load().TaskbarItems,i=>i.Enabled).Metric);
    }

    [Fact] public void TaskbarLayoutPersistsSeparatelyFromDashboard()
    {
        var store=new SettingsStore(folder.FullName);
        var s=store.Load();
        Assert.Equal(6,s.TaskbarItems.Count);
        s.TaskbarScreen="@primary";
        s.TaskbarAnchor=TaskbarAnchor.End;
        s.TaskbarItems.Reverse();
        var ag=s.TaskbarItems.First();
        ag.Color="#FF5511";ag.WeeklyColor="#8844CC";ag.FontSize=16;
        s.TaskbarItems[2].Enabled=false;
        s.Widgets.Clear();
        store.Save(s);
        var result=store.Load();
        Assert.Equal(s.TaskbarItems,result.TaskbarItems);
        Assert.Equal(2,result.TaskbarItems.Count(i=>i.IsAi&&i.Enabled));
        Assert.Equal(TaskbarMetric.Antigravity,result.TaskbarItems[0].Metric);
        Assert.Equal(("@primary",TaskbarAnchor.End),(result.TaskbarScreen,result.TaskbarAnchor));
        Assert.Empty(result.Widgets);
    }

    [Fact] public void ProtectAgainstInvalidLayoutAndRetainValidItems()
    {
        var s=new AppSettings{TaskbarAnchor=(TaskbarAnchor)987,TaskbarItems=[
            new(){Metric=TaskbarMetric.Memory,FontSize=54,Color="bad",Enabled=true},
            new(){Metric=TaskbarMetric.Memory},new(){Metric=(TaskbarMetric)99},null!,
            new(){Metric=TaskbarMetric.Codex,WeeklyColor=null!,Color="#B456Fa",FontSize=-1}
        ]};
        SettingsStore.Normalize(s);
        Assert.Equal(TaskbarAnchor.Custom,s.TaskbarAnchor);
        Assert.Equal(6,s.TaskbarItems.Select(i=>i.Metric).Distinct().Count());
        Assert.Equal(6,s.TaskbarItems.Count);
        Assert.Equal(18,s.TaskbarItems[0].FontSize);
        Assert.True(s.TaskbarItems[0].Enabled);
        Assert.Equal(9,s.TaskbarItems[1].FontSize);
        Assert.Equal("#B456Fa",s.TaskbarItems[1].Color);
        Assert.All(s.TaskbarItems,i=>Assert.True(TaskbarLayout.IsColor(i.Color)&&TaskbarLayout.IsColor(i.WeeklyColor)));
    }
}
