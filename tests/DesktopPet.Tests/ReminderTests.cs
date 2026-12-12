using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;
public class ReminderTests
{
    static readonly DateTimeOffset Mon=new(2026,12,14,9,0,0,TimeSpan.Zero);
    static Reminder Item(Schedule type)=>new(){Type=type,Title="Task",Zone="UTC",Time=new(9,0),Start=new(2026,12,14)};
    [Fact] public void Calendar()
    {
        var r=Item(Schedule.Once);
        Assert.Equal(Mon,ReminderScheduler.Next(r,Mon.AddDays(-10)));
        Assert.Null(ReminderScheduler.Next(r,Mon));
        Assert.Equal(Mon.AddDays(1),ReminderScheduler.Next(Item(Schedule.Daily),Mon));
        Assert.Equal(Mon.AddDays(4),ReminderScheduler.Next(Item(Schedule.Weekly) with { Days=[DayOfWeek.Friday] },Mon));
        Assert.Equal(Mon.AddMinutes(45),ReminderScheduler.Next(Item(Schedule.Interval),Mon.AddSeconds(7)));
        var monthly=Item(Schedule.Monthly) with {Day=31};
        var jan=Mon.AddMonths(1).AddDays(17);
        Assert.Equal(jan.AddMonths(2),ReminderScheduler.Next(monthly,jan));
        Assert.Equal(jan.AddMonths(1),ReminderScheduler.Next(monthly with {MonthEnd=MonthEnd.LastDay},jan));
    }
    [Fact] public void WindowBoundaries()
    {
        var r=Item(Schedule.Window) with {Days=[DayOfWeek.Monday,DayOfWeek.Tuesday],Minutes=60,End=new(2026,12,15)};
        Assert.Equal(Mon,ReminderScheduler.Next(r,Mon.AddDays(-8)));
        Assert.Equal(Mon.AddHours(9),ReminderScheduler.Next(r,Mon.AddHours(8)));
        Assert.Equal(Mon.AddDays(1),ReminderScheduler.Next(r,Mon.AddHours(9)));
        Assert.Null(ReminderScheduler.Next(r,Mon.AddDays(1).AddHours(10)));
    }
    [Fact] public void SpringGapAndFallFold()
    {
        var r=Item(Schedule.Daily) with {Start=new(2026,1,1),Time=new(2,30),Zone="America/New_York"};
        DateTimeOffset U(int m,int d,int h,int min=0)=>new(2026,m,d,h,min,0,TimeSpan.Zero);
        Assert.Equal(U(3,8,7),ReminderScheduler.Next(r,U(3,8,1)));
        r=r with {Time=new(1,30)};
        Assert.Equal(U(11,1,5,30),ReminderScheduler.Next(r,U(11,1,1)));
        Assert.Equal(U(11,2,6,30),ReminderScheduler.Next(r,U(11,1,6)));
    }
    [Theory]
    [InlineData(Missed.Skip,Resolution.Skipped)]
    [InlineData(Missed.NotifyOnce,Resolution.Pending)]
    public void ResumeOnlyOnce(Missed missed,Resolution status)
    {
        var r=Item(Schedule.Interval) with {Next=Mon,Missed=missed};
        var now=Mon.AddDays(50);
        var d=ReminderScheduler.Tick(new(){Reminders=[r]},now,true);
        Assert.Equal(status,Assert.Single(d.History).Result);
        Assert.Same(d,ReminderScheduler.Tick(d,now));
        Assert.True(d.Reminders[0].Next>now);
    }
    [Fact] public async Task RestartSnoozeBackupAndRecovery()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var s=new SettingsStore(root.FullName);
            var store=new AssistantStore(s);
            store.Save(Item(Schedule.Daily),Mon.AddMinutes(-1));
            store.Update(d=>ReminderScheduler.Tick(d,Mon));
            store.Update(d=>ReminderScheduler.Resolve(d,d.History[0].Id,Resolution.Snoozed,Mon,10));
            var again=new AssistantStore(s);
            Assert.Equal(Mon.AddDays(1),again.Data.Reminders[0].Next);
            Assert.Equal(Mon.AddMinutes(10),ReminderScheduler.Earliest(again.Data));
            using var stream=new MemoryStream();
            await again.Export(stream);
            stream.Position=0;
            again.Delete(again.Data.Reminders[0].Id);
            await again.Restore(stream);
            again.Update(d=>ReminderScheduler.Tick(d,Mon.AddMinutes(10)));
            Assert.Empty(again.Data.Snoozes);
            Assert.Equal(2,again.Data.History.Length);
            File.WriteAllText(Path.Combine(root.FullName,"assistant-v1.json"),"{");
            var recovered=new AssistantStore(s);
            Assert.True(recovered.Recovered);
            Assert.Single(recovered.Data.Snoozes);
        }
        finally{root.Delete(true);}
    }
    [Theory]
    [InlineData(Resolution.Done)]
    [InlineData(Resolution.Skipped)]
    public void EndOnce(Resolution result)
    {
        var d=ReminderScheduler.Tick(new(){Reminders=[Item(Schedule.Once) with {Next=Mon}]},Mon);
        var done=ReminderScheduler.Resolve(d,d.History[0].Id,result,Mon);
        Assert.True(done.Reminders[0].Completed);
        Assert.Equal(result,done.History[0].Result);
    }
}
