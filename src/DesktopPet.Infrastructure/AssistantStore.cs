using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

// Single snapshot transaction: the cursor or next occurrence and its notices commit together.
public sealed class AssistantStore
{
    readonly string path;
    readonly object gate=new();
    volatile AssistantData current;
    public AssistantData Data=>current;
    public event Action? Changed;
    public event Action<Notice[]>? Published;
    public bool Recovered { get; }
    public AssistantStore(SettingsStore settings)
    {
        path=Path.Combine(settings.Root,"assistant-v1.json");
        current=new();
        foreach(var candidate in new[]{path,path+".bak"})
        {
            if(!File.Exists(candidate))continue;
            try
            {
                var data=JsonSerializer.Deserialize<AssistantData>(File.ReadAllBytes(candidate),SettingsStore.Json)!;
                Validate(data);
                current=data;
                return;
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {
                Recovered=true;
                settings.Log("Assistant snapshot rejected: "+ex.GetType().Name);
                try{File.Move(candidate,candidate+"."+Guid.NewGuid().ToString("N")+".invalid");}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
    static void Validate(AssistantData data)
    {
        if(data.Version!=1 || data.Reminders.Select(r=>r.Id).Distinct().Count()!=data.Reminders.Length ||
            data.Accounts.Select(a=>a.Id).Distinct().Count()!=data.Accounts.Length ||
            data.Snoozes.Any(s=>s.ReminderId==null) || data.History.Any(n=>n.Title==null || n.Text==null || n.SourceId==null)
            || data.Mailboxes.Values.Any(s=>s.Seen==null))throw new InvalidDataException();
        foreach(var a in data.Accounts)
            if(!Guid.TryParseExact(a.Id,"N",out _) || !Enum.IsDefined(a.Provider) || a.Minutes is not (1 or 2 or 5 or 10 or 15)
                || new[]{a.Address,a.Host,a.ClientId,a.Allow,a.Block,a.Include,a.Exclude,a.Folder}.Any(x=>x==null))
                throw new InvalidDataException();
        foreach(var r in data.Reminders)
        {
            if(!Guid.TryParseExact(r.Id,"N",out _))throw new InvalidDataException();
            ReminderScheduler.Validate(r);
        }
    }

    public void Update(Func<AssistantData,AssistantData> change)
    {
        Notice[] notify;
        lock(gate)
        {
            var next=change(current);
            if(ReferenceEquals(current,next))return;
            Validate(next);
            var old=current.History.Select(n=>n.Id).ToHashSet();
            notify=next.History.Where(n=>n.Result==Resolution.Pending && !old.Contains(n.Id)).ToArray();
            var temp=path+".tmp";
            using(var stream=File.Create(temp))
            {
                JsonSerializer.Serialize(stream,next,SettingsStore.Json);
                stream.Flush(true);
            }
            if(File.Exists(path))File.Replace(temp,path,path+".bak");
            else File.Move(temp,path);
            current=next;
        }
        Changed?.Invoke();
        if(notify.Length>0)Published?.Invoke(notify);
    }

    public void Save(Reminder item,DateTimeOffset now)
    {
        var r=ReminderScheduler.Plan(item with {Completed=false},now);
        Update(d=>d with { Reminders=[..d.Reminders.Where(x=>x.Id!=r.Id),r] });
    }
    public void Delete(string id)=>Update(d=>d with {
        Reminders=d.Reminders.Where(r=>r.Id!=id).ToArray(), Snoozes=d.Snoozes.Where(s=>s.ReminderId!=id).ToArray(),
        History=d.History.Select(n=>n.Mail==null && n.SourceId==id && n.Result==Resolution.Pending?n with { Result=Resolution.Skipped }:n).ToArray()
    });

    sealed record Backup(int Version,Reminder[] Reminders,Snooze[] Snoozes);
    public async Task Export(Stream destination)
    {
        var d=Data;
        await JsonSerializer.SerializeAsync(destination,new Backup(1,d.Reminders,d.Snoozes),SettingsStore.Json);
    }
    public async Task Restore(Stream source)
    {
        var b=await JsonSerializer.DeserializeAsync<Backup>(source,SettingsStore.Json);
        if(b is not {Version:1,Reminders:not null,Snoozes:not null})throw new InvalidDataException();
        // Merge missing IDs only. Restoring an older backup cannot rewind a live schedule.
        Update(d=>{
            var add=b.Reminders.Where(r=>d.Reminders.All(x=>x.Id!=r.Id)).ToArray();
            var merged=d with {
                Reminders=[..d.Reminders,..add],
                Snoozes=[..d.Snoozes,..b.Snoozes.Where(s=>add.Any(r=>r.Id==s.ReminderId))]
            };
            Validate(merged);
            return merged;
        });
    }
}

public sealed class ReminderService(AssistantStore store,SettingsStore settings)
{
    readonly SemaphoreSlim wake=new(0,1);
    void Wake(){try{wake.Release();}catch(SemaphoreFullException){}}
    public async Task RunAsync(CancellationToken token)
    {
        store.Changed+=Wake;
        bool first=true;
        try
        {
            while(!token.IsCancellationRequested)
            {
                var delay=TimeSpan.FromMinutes(1);
                try
                {
                    store.Update(d=>ReminderScheduler.Tick(d,DateTimeOffset.UtcNow,first));
                    first=false;
                    if(ReminderScheduler.Earliest(store.Data) is {} next)
                    {
                        var remaining=next-DateTimeOffset.UtcNow;
                        // Recheck wall time after sleep and clock changes, even if monotonic timers paused.
                        delay=TimeSpan.FromMilliseconds(Math.Clamp(remaining.TotalMilliseconds,1,15000));
                    }
                }
                catch(Exception ex){settings.Log("Reminder retry: "+ex.GetType().Name);}
                await wake.WaitAsync(delay,token);
            }
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        finally{store.Changed-=Wake;}
    }
}
