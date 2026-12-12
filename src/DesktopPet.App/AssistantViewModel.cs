using System.Diagnostics;
using Avalonia.Threading;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;

public sealed class AssistantViewModel : IDisposable
{
    readonly CancellationTokenSource stop=new();
    readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(45)};
    readonly SecretVault vault;
    readonly OAuthClient oauth;
    readonly ReminderService reminders;
    readonly EmailSyncService mail;
    readonly AssistantStore store;
    public AssistantData Data=>store.Data;
    public bool Recovered=>store.Recovered;
    public bool Busy(string id)=>mail.Busy(id);
    public event Action? Changed;
    public event Action<Notice[]>? Published;
    public event Action? Completed;
    public AssistantViewModel(SettingsStore settings,IEmailProvider[]? sources=null)
    {
        store=new(settings);
        vault=new(settings);
        oauth=new(http,vault);
        var api=new MailHttp(http,oauth);
        mail=new(store,sources??[new GmailProvider(api),new MicrosoftGraphProvider(api),new ImapProvider(vault)],settings);
        reminders=new(store,settings);
        store.Changed+=Refresh;
        mail.Activity+=Refresh;
        store.Published+=notices=>Dispatcher.UIThread.Post(()=>{if(!stop.IsCancellationRequested)Published?.Invoke(notices);});
    }
    void Refresh()=>Dispatcher.UIThread.Post(()=>{if(!stop.IsCancellationRequested)Changed?.Invoke();});
    public void Start()
    {
        _=Task.Run(()=>reminders.RunAsync(stop.Token));
        _=Task.Run(()=>mail.RunAsync(stop.Token));
    }
    public void Dispose(){stop.Cancel();http.Dispose();}

    public Task Sync(string id)=>Task.Run(()=>mail.SyncAsync(id,true,stop.Token));
    public Task SaveAccount(EmailAccount a,string secret,bool authorize)=>Task.Run(async ()=>{
        if(string.IsNullOrWhiteSpace(a.Address) || a.Address.Any(char.IsControl)
           || (a.Provider==MailProvider.Imap && (Uri.CheckHostName(a.Host)==UriHostNameType.Unknown || string.IsNullOrWhiteSpace(a.Folder))))
            throw new ArgumentException("检查账号与服务器 / Check account and host");
        var gate=mail.Gate(a.Id);
        await gate.WaitAsync(stop.Token);
        try
        {
            var old=Data.Accounts.FirstOrDefault(x=>x.Id==a.Id);
            if(Data.Accounts.Any(x=>x.Id!=a.Id && x.Provider==a.Provider &&
                string.Equals(x.Address,a.Address,StringComparison.OrdinalIgnoreCase) && x.Host==a.Host && x.Folder==a.Folder))
                throw new ArgumentException("账号已存在 / Duplicate account");
            var reset=old==null || !old.SameIdentity(a);
            if(a.Provider==MailProvider.Imap && !string.IsNullOrEmpty(secret))vault.Write(a,"password",secret);
            if(authorize)
            {
                try{await oauth.AuthorizeAsync(a,secret,stop.Token);}
                catch(Exception){throw new InvalidOperationException("授权未完成，请检查客户端配置 / Authorization incomplete. Check client settings.");}
            }
            else if(a.Provider==MailProvider.Gmail && !string.IsNullOrEmpty(secret))vault.Write(a,"client",secret);
            store.Update(d=>{
                var states=new Dictionary<string,EmailSyncState>(d.Mailboxes);
                if(reset || authorize)states.Remove(a.Id);
                return d with {Accounts=[..d.Accounts.Where(x=>x.Id!=a.Id),a],Mailboxes=states,
                    History=reset?d.History.Where(n=>n.SourceId!=a.Id).ToArray():d.History};
            });
            if(old!=null && reset && !old.SameIdentity(a with {Folder=old.Folder}))Forget(old);
        }
        finally{gate.Release();}
        if(a.Enabled)await mail.SyncAsync(a.Id,true,stop.Token);
    });
    void Forget(EmailAccount a)
    {
        foreach(var slot in new[]{"client","password","refresh","access","expiry"})vault.Write(a,slot,null);
    }
    public Task DeleteAccount(EmailAccount account)=>Task.Run(async ()=>{
        var gate=mail.Gate(account.Id);
        await gate.WaitAsync(stop.Token);
        try
        {
            Forget(account);
            store.Update(d=>{
                var states=new Dictionary<string,EmailSyncState>(d.Mailboxes);
                states.Remove(account.Id);
                return d with { Accounts=d.Accounts.Where(a=>a.Id!=account.Id).ToArray(),Mailboxes=states,
                    History=d.History.Where(n=>n.SourceId!=account.Id).ToArray() };
            });
        }
        finally{gate.Release();}
    });
    public Task Save(Reminder r)=>Task.Run(()=>store.Save(r,DateTimeOffset.UtcNow));
    public Task Delete(Reminder r)=>Task.Run(()=>store.Delete(r.Id));
    public Task Enable(Reminder r)=>Task.Run(()=>store.Update(d=>d with {
        Reminders=d.Reminders.Select(x=>x.Id!=r.Id?x:x.Enabled?x with {Enabled=false,Next=null}:
            x.Type==Schedule.Once && x.Start<=DateOnly.FromDateTime(DateTime.Now) && d.Snoozes.Any(s=>s.ReminderId==x.Id)?
                x with {Enabled=true}:ReminderScheduler.Plan(x with {Enabled=true},DateTimeOffset.UtcNow)).ToArray()
    }));
    public Task Export(Stream destination)=>store.Export(destination);
    public Task Restore(Stream source)=>Task.Run(()=>store.Restore(source));
    public async Task Resolve(Notice n,Resolution result,int minutes=0)
    {
        await Task.Run(()=>store.Update(d=>ReminderScheduler.Resolve(d,n.Id,result,DateTimeOffset.UtcNow,minutes)));
        if(result==Resolution.Done && n.Mail==null)Completed?.Invoke();
    }
    public Task Remove(string? id)=>Task.Run(()=>store.Update(d=>{
        foreach(var n in d.History.Where(n=>id==null || n.Id==id))
            if(n.Result==Resolution.Pending)d=ReminderScheduler.Resolve(d,n.Id,Resolution.Skipped,DateTimeOffset.UtcNow);
        return d with {History=id==null?[]:d.History.Where(n=>n.Id!=id).ToArray()};
    }));
    public static bool Trusted(EmailAccount a,Uri uri)=>a.Provider switch {
        MailProvider.Gmail=>uri.Scheme=="https" && uri.Host=="mail.google.com" && uri.IsDefaultPort && uri.UserInfo=="",
        MailProvider.Microsoft=>uri.Scheme=="https" && uri.Host is "outlook.office.com" or "outlook.office365.com" or "outlook.live.com" &&
            uri.IsDefaultPort && uri.UserInfo=="",
        _=>uri.Scheme==(a.StartTls?"imap":"imaps") && uri.Host.Equals(a.Host,StringComparison.OrdinalIgnoreCase) &&
            uri.Port==a.Port && uri.AbsolutePath.Contains(";UID=",StringComparison.OrdinalIgnoreCase)
    };
    public async Task Open(Notice notice)
    {
        var a=Data.Accounts.FirstOrDefault(a=>a.Id==notice.SourceId);
        if(a==null || !Uri.TryCreate(notice.Mail?.WebUrl,UriKind.Absolute,out var url) || !Trusted(a,url))
            throw new InvalidOperationException("无法打开此邮件 / Mail link unavailable");
        try{Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true})?.Dispose();}
        catch{throw new InvalidOperationException("请配置邮件客户端 / Configure a mail client");}
        if(notice.Result==Resolution.Pending)await Resolve(notice,Resolution.Done);
    }
}
