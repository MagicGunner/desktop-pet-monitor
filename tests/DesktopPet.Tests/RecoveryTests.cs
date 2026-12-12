using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;
public partial class MailTests
{
    [Fact] public async Task GmailExpiredHistoryRebuildsWithoutAlerts()
    {
        var api=Api(req=>req.RequestUri!.AbsolutePath.Split('/').Last() switch{
            "history"=>"404",
            "profile"=>"""{"emailAddress":"reader@example.test","historyId":"88"}""",
            _=>"""{"messagesUnread":43}"""
        });
        var sync=await new GmailProvider(api).SyncAsync(Account,new(){Cursor="expired"},default);
        Assert.True(sync.Reset);
        Assert.Equal("88",sync.Cursor);
        Assert.Empty(sync.Changes);
        Assert.Equal(43,sync.Unread);
    }

    [Fact] public async Task RetryAfterAndRevokedGrant()
    {
        using var response=new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter=new(TimeSpan.FromMinutes(4));
        var error=Assert.Throws<MailFailure>(()=>MailHttp.Check(response));
        Assert.Equal(Connection.Limited,error.Status);
        Assert.Equal(TimeSpan.FromMinutes(4),error.Retry);
        var vault=new Vault();
        vault.Keys["refresh"]="fixture";
        using var client=new HttpClient(new Mock(_=>"400"));
        var flow=new OAuthClient(client,vault);
        var a=Account with {Provider=MailProvider.Microsoft};
        var url=OAuthClient.AuthorizationUrl(a,"http://localhost:5000/","state","sample");
        Assert.Contains("Mail.ReadBasic",url);
        Assert.DoesNotContain("Mail.ReadWrite",url);
        var failed=await Assert.ThrowsAsync<MailFailure>(()=>flow.GetAsync(a,false,default));
        Assert.Equal(Connection.Reauthorize,failed.Status);
    }

    [Fact] public async Task RecoveryServiceWakesOnSaveAndCancels()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var settings=new SettingsStore(root.FullName);
            var store=new AssistantStore(settings);
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var service=new ReminderService(store,settings);
            var hit=new TaskCompletionSource<Notice[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            store.Published+=n=>hit.TrySetResult(n);
            var running=service.RunAsync(timeout.Token);
            var due=DateTimeOffset.UtcNow.AddMilliseconds(400);
            store.Save(new(){Title="Wake",Zone="UTC",Start=DateOnly.FromDateTime(due.Date),Time=TimeOnly.FromDateTime(due.DateTime)},DateTimeOffset.UtcNow);
            var notice=Assert.Single(await hit.Task.WaitAsync(timeout.Token));
            Assert.True(notice.At>=due);
            timeout.Cancel();
            await running;
            Assert.Single(new AssistantStore(settings).Data.History);
        }
        finally{root.Delete(true);}
    }

    [Fact] public void SpringWindowMovesToValidWallTime()
    {
        var r=new Reminder{Title="Gap",Type=Schedule.Window,Zone="America/New_York",Start=new(2026,3,8),
            Time=new(2,30),Until=new(4,0),Minutes=60};
        var expected=new DateTimeOffset(2026,3,8,7,0,0,TimeSpan.Zero);
        Assert.Equal(expected,ReminderScheduler.Next(r,expected.AddHours(-1)));
        Assert.Equal(expected.AddMinutes(30),ReminderScheduler.Next(r,expected));
    }
}
