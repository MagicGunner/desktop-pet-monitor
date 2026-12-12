using System.Collections.Concurrent;
using System.Diagnostics;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

public sealed class EmailSyncService(AssistantStore store,IEnumerable<IEmailProvider> providers,SettingsStore settings)
{
    readonly Dictionary<MailProvider,IEmailProvider> sources=providers.ToDictionary(p=>p.ProviderId);
    readonly ConcurrentDictionary<string,SemaphoreSlim> gates=new();
    public SemaphoreSlim Gate(string id)=>gates.GetOrAdd(id,_=>new(1,1));
    public bool Busy(string id)=>Gate(id).CurrentCount==0;
    public event Action? Activity;

    public async Task RunAsync(CancellationToken token)
    {
        var jobs=new Dictionary<string,Task>();
        try
        {
            using var timer=new PeriodicTimer(TimeSpan.FromSeconds(15));
            do
            {
                foreach(var key in jobs.Where(p=>p.Value.IsCompleted).Select(p=>p.Key).ToArray())jobs.Remove(key);
                foreach(var account in store.Data.Accounts)
                    if(account.Enabled && !jobs.ContainsKey(account.Id))
                        jobs.Add(account.Id,Task.Run(()=>SyncAsync(account.Id,false,token)));
            }while(await timer.WaitForNextTickAsync(token));
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        finally{await Task.WhenAll(jobs.Values);}
    }

    public async Task SyncAsync(string id,bool force,CancellationToken token)
    {
        var gate=Gate(id);
        if(!gate.Wait(0))return;
        bool started=false;
        try
        {
            var data=store.Data;
            if(data.Accounts.FirstOrDefault(a=>a.Id==id && a.Enabled) is not {} account)return;
            var state=data.Mailboxes.GetValueOrDefault(id)??new();
            var now=DateTimeOffset.UtcNow;
            if((!force || state.Status==Connection.Limited) && state.RetryAt>now)return;
            started=true;
            Activity?.Invoke();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(10));
            var clock=Stopwatch.StartNew();
            EmailSyncResult result;
            try
            {
                result=await sources[account.Provider].SyncAsync(account,state,timeout.Token);
                token.ThrowIfCancellationRequested();
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested){return;}
            catch(Exception e)
            {
                var failure=e as MailFailure;
                var status=failure?.Status??Connection.Retry;
                var seconds=status is Connection.Reauthorize or Connection.NotConfigured?900:
                    Math.Max(failure?.Retry?.TotalSeconds??0,Math.Min(1800,30*Math.Pow(2,Math.Min(6,state.Failures))));
                store.Update(d=>Replace(d,account,state with {Status=status,Failures=Math.Min(10,state.Failures+1),
                    RetryAt=DateTimeOffset.UtcNow.AddSeconds(Math.Min(seconds,86400)),DurationMs=clock.ElapsedMilliseconds},[]));
                return;
            }
            var end=DateTimeOffset.UtcNow;
            var seen=state.Seen.ToHashSet();
            var notices=new List<Notice>();
            var local=TimeOnly.FromDateTime(end.LocalDateTime);
            if(state.Cursor!=null && !result.Reset)
                foreach(var message in result.Changes.OrderByDescending(m=>m.ReceivedAt))
                {
                    if(!seen.Add(message.MessageId) || !account.Allows(message,local))continue;
                    // IMAP INTERNALDATE has only second precision. UIDNEXT already gives a strict baseline.
                    if(account.Provider!=MailProvider.Imap && message.ReceivedAt<state.Baseline)continue;
                    var clean=message with { Preview=null, Subject=account.Privacy==MailPrivacy.SenderAndSubject?Clean(message.Subject):"",
                        SenderName=account.Privacy==MailPrivacy.CountOnly?"":Clean(message.SenderName),
                        SenderAddress=account.Privacy==MailPrivacy.CountOnly?"":Clean(message.SenderAddress) };
                    var sender=string.IsNullOrWhiteSpace(clean.SenderName)?clean.SenderAddress:clean.SenderName;
                    var text=account.Privacy switch {
                        MailPrivacy.CountOnly=>$"未读 / Unread · {result.Unread}",
                        MailPrivacy.HideSubject=>sender,
                        _=>sender+"  ·  "+clean.Subject
                    };
                    notices.Add(new(id,account.Address,text,end,"Mail",50,account.Sound,true,clean));
                }
            var updated=new EmailSyncState {
                Cursor=result.Cursor,LastSyncAt=end,Unread=result.Unread,Status=Connection.Connected,
                RetryAt=end.AddMinutes(account.Minutes),DurationMs=clock.ElapsedMilliseconds,
                Baseline=result.Reset || state.Cursor==null?now:state.Baseline,
                Seen=result.Changes.OrderByDescending(m=>m.ReceivedAt).Select(m=>m.MessageId).Concat(state.Seen).Distinct().Take(4096).ToArray()
            };
            store.Update(d=>Replace(d,account,updated,notices));
        }
        catch(Exception ex){settings.Log("Mail state retry: "+ex.GetType().Name);}
        finally{gate.Release();if(started)Activity?.Invoke();}
    }

    static string Clean(string value)=>new(value.Where(c=>!char.IsControl(c) && c is not (>= '\u202a' and <= '\u202e')).Take(512).ToArray());

    static AssistantData Replace(AssistantData data,EmailAccount a,EmailSyncState state,List<Notice> events)
    {
        if(!data.Accounts.Contains(a))return data;
        return (data with {Mailboxes=new(data.Mailboxes){[a.Id]=state}}).Append(events);
    }
}
