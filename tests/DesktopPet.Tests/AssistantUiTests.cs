using DesktopPet.App;
using DesktopPet.Core;

namespace DesktopPet.Tests;
public class AssistantUiTests
{
    [Fact] public void MetricsHaveIndependentCountsAndDeadline()
    {
        var a=new EmailAccount();
        var b=new EmailAccount();
        var now=DateTimeOffset.UtcNow;
        var r=new Reminder{Next=now.AddHours(1)};
        var s=new EmailSyncState{Unread=7,Status=Connection.Connected};
        var d=new AssistantData{Accounts=[a,b],Mailboxes=new(){[a.Id]=s,[b.Id]=s},Reminders=[r],Snoozes=[new(r.Id,now.AddMinutes(5))],
            History=[new(r.Id,"Title","",now,"Reminder",10,false,true)]};
        var values=MonitorViewModel.AssistantMetrics(d);
        Assert.Equal(14,values["mail.unread"].Value);
        Assert.Equal(7,values["mail."+a.Id].Value);
        Assert.Equal(1,values["reminders.pending"].Value);
        Assert.Equal(now.AddMinutes(5),values["reminders.next"].ResetAt);
        Assert.Equal(7,MonitorViewModel.AssistantMetrics(d with {Accounts=[a,b with {Enabled=false}]})["mail.unread"].Value);
        Assert.Null(MonitorViewModel.AssistantMetrics(d with {Mailboxes=[]})["mail.unread"].Value);
    }

    [Fact] public void ApprovedMailLocationsOnly()
    {
        var a=new EmailAccount();
        Assert.True(AssistantViewModel.Trusted(a,new("https://mail.google.com/mail/u/0/#inbox/123")));
        Assert.False(AssistantViewModel.Trusted(a,new("https://mail.google.com.example.test/")));
        Assert.False(AssistantViewModel.Trusted(a,new("file:///tmp/readme")));
        Assert.False(AssistantViewModel.Trusted(a,new("https://example.test/")));
        Assert.True(AssistantViewModel.Trusted(a with {Provider=MailProvider.Microsoft},new("https://outlook.office.com/mail/abc")));
    }
}
