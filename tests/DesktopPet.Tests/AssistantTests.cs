using DesktopPet.Core;
using DesktopPet.Infrastructure;
namespace DesktopPet.Tests;

public partial class MailTests
{
    sealed class Source : IEmailProvider
    {
        public MailProvider ProviderId=>MailProvider.Gmail;
        public int Calls;
        public Exception? Failure;
        public TaskCompletionSource? Hold;
        public async Task<EmailSyncResult> SyncAsync(EmailAccount account,EmailSyncState state,CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            if(Hold!=null)await Hold.Task.WaitAsync(token);
            if(Failure!=null && account.Address.StartsWith("reader"))throw Failure;
            var message=new EmailMessage(state.Cursor==null?"old":"new","Author","writer@example.test","Invoice",DateTimeOffset.UtcNow,false,"");
            return new("cursor",2,[message,message,message with {MessageId="historical",ReceivedAt=DateTimeOffset.UnixEpoch}]);
        }
    }

    [Fact] public async Task BaselinePrivacyIsolationAndRestart()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var settings=new SettingsStore(root.FullName);
            var store=new AssistantStore(settings);
            var a=Account with { Privacy=MailPrivacy.HideSubject };
            var b=Account with {Address="other@example.test"};
            store.Update(d=>d with {Accounts=[a,b]});
            var source=new Source{Hold=new()};
            var sync=new EmailSyncService(store,[source],settings);
            var first=sync.SyncAsync(a.Id,false,default);
            await sync.SyncAsync(a.Id,true,default);
            Assert.Equal(1,source.Calls);
            source.Hold.SetResult();
            await first;
            Assert.Empty(store.Data.History);
            var again=new AssistantStore(settings);
            sync=new(again,[source],settings);
            await sync.SyncAsync(a.Id,true,default);
            await sync.SyncAsync(a.Id,true,default);
            var notice=Assert.Single(again.Data.History);
            Assert.Equal("Mail",notice.Action);
            Assert.Equal("",notice.Mail!.Subject);
            Assert.DoesNotContain("Invoice",File.ReadAllText(Path.Combine(root.FullName,"assistant-v1.json")));
            Assert.Equal("cursor",again.Data.Mailboxes[a.Id].Cursor);
            source.Failure=new HttpRequestException();
            await Task.WhenAll(sync.SyncAsync(a.Id,true,default),sync.SyncAsync(b.Id,true,default));
            Assert.Equal(Connection.Retry,again.Data.Mailboxes[a.Id].Status);
            Assert.Equal(Connection.Connected,again.Data.Mailboxes[b.Id].Status);
            source.Failure=new MailFailure(Connection.Limited,TimeSpan.FromMinutes(3));
            await sync.SyncAsync(a.Id,true,default);
            Assert.True(again.Data.Mailboxes[a.Id].RetryAt>DateTimeOffset.UtcNow.AddMinutes(2));
            int count=source.Calls;
            await sync.SyncAsync(a.Id,true,default);
            Assert.Equal(count,source.Calls);
            source.Failure=null;
            await sync.SyncAsync(b.Id,true,default);
            Assert.Equal(2,again.Data.History.Length);
        }
        finally{root.Delete(true);}
    }

    [Fact] public void FilteringQuietAndOrder()
    {
        var a=Account with {Allow="j@example.test",Include="Report,Invoice",QuietStart=new(23,0),QuietEnd=new(7,0)};
        var m=new EmailMessage("id","Jo","J@example.test","report",DateTimeOffset.UtcNow,false,"");
        Assert.True(a.Allows(m,new(8,0)));
        Assert.False(a.Allows(m,new(23,0)));
        Assert.False(a.Allows(m,new(6,0)));
        Assert.False(a.Allows(m with {IsRead=true},new(8,0)));
        Assert.False((a with {Block="j@example.test"}).Allows(m,new(8,0)));
        Assert.False((a with {Exclude="repo"}).Allows(m,new(8,0)));
        var queue=new NoticeQueue();
        var normal=new Notice("a","Title","",m.ReceivedAt,"Reminder",10,false,true);
        var mail=normal with {Id="b",Action="Mail",Mail=m,Priority=50};
        var high=normal with {Id="c",Priority=90};
        var data=new AssistantData{History=[normal,mail,high]};
        queue.Add(data.History);
        queue.Add([high]);
        Assert.Null(queue.Next(data,true));
        Assert.Equal(high,queue.Next(data,false));
        Assert.Equal(mail,queue.Next(data,false));
        Assert.Equal(normal,queue.Next(data,false));
        Assert.Null(queue.Next(data,false));
        var pet=new PetManifest{Actions=new(){["Interaction"]=new(){Frames=["i"]}}};
        Assert.Equal("Interaction",normal.ResolveAction(pet));
        Assert.Equal("Interaction",mail.ResolveAction(pet));
        pet.Actions.Add("mail",new(){Frames=["m"]});
        Assert.Equal("mail",mail.ResolveAction(pet));
    }
}
