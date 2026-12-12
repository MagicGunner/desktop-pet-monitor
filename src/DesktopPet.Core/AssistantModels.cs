namespace DesktopPet.Core;

public enum MailProvider { Gmail, Microsoft, Imap }
public enum MailPrivacy { SenderAndSubject, HideSubject, CountOnly }
public enum Connection { NotConfigured, Connected, Retry, Limited, Reauthorize, Disabled }

public sealed record EmailAccount
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public MailProvider Provider { get; init; }
    public string Address { get; init; } = "";
    public string ClientId { get; init; } = "";
    public string Host { get; init; } = "";
    public int Port { get; init; } = 993;
    public bool StartTls { get; init; }
    public string Folder { get; init; } = "INBOX";
    public bool Enabled { get; init; } = true;
    public int Minutes { get; init; } = 2;
    public bool Notify { get; init; } = true;
    public bool Sound { get; init; }
    public bool UnreadOnly { get; init; } = true;
    public MailPrivacy Privacy { get; init; }
    public string Allow { get; init; } = "";
    public string Block { get; init; } = "";
    public string Include { get; init; } = "";
    public string Exclude { get; init; } = "";
    public TimeOnly QuietStart { get; init; }
    public TimeOnly QuietEnd { get; init; }

    public bool SameIdentity(EmailAccount other) =>
        (Provider,Address,ClientId,Host,Port,StartTls,Folder) ==
        (other.Provider,other.Address,other.ClientId,other.Host,other.Port,other.StartTls,other.Folder);

    public bool Allows(EmailMessage m, TimeOnly local)
    {
        static bool Matches(string list,string text,bool exact=false) =>
            list.Split([',',';','，','；'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
                .Any(k=>exact?text.Equals(k,StringComparison.OrdinalIgnoreCase):text.Contains(k,StringComparison.OrdinalIgnoreCase));
        bool quiet=QuietStart<=QuietEnd ? local>=QuietStart && local<QuietEnd : local>=QuietStart || local<QuietEnd;
        return Enabled && Notify && !quiet && (!UnreadOnly || !m.IsRead) &&
            (string.IsNullOrWhiteSpace(Allow) || Matches(Allow,m.SenderAddress,true)) && !Matches(Block,m.SenderAddress,true) &&
            (string.IsNullOrWhiteSpace(Include) || Matches(Include,m.Subject)) && !Matches(Exclude,m.Subject);
    }
}

public sealed record EmailMessage(string MessageId,string SenderName,string SenderAddress,string Subject,
    DateTimeOffset ReceivedAt,bool IsRead,string WebUrl,string Folder="INBOX",string? Preview=null);

public sealed record EmailSyncState
{
    public string? Cursor { get; init; }
    public DateTimeOffset? LastSyncAt { get; init; }
    public DateTimeOffset? Baseline { get; init; }
    public int? Unread { get; init; }
    public string[] Seen { get; init; } = [];
    public Connection Status { get; init; }
    public DateTimeOffset RetryAt { get; init; }
    public int Failures { get; init; }
    public long DurationMs { get; init; }
}

public sealed record EmailSyncResult(string Cursor,int Unread,IReadOnlyList<EmailMessage> Changes,bool Reset=false);
public interface IEmailProvider
{
    MailProvider ProviderId { get; }
    Task<EmailSyncResult> SyncAsync(EmailAccount account,EmailSyncState state,CancellationToken token);
}

public enum Schedule { Once, Daily, Weekly, Monthly, Interval, Window }
public enum Missed { Skip, NotifyOnce }
public enum MonthEnd { Skip, LastDay }
public sealed record Reminder
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";
    public Schedule Type { get; init; }
    public DateOnly Start { get; init; } = DateOnly.FromDateTime(DateTime.Now);
    public DateOnly? End { get; init; }
    public TimeOnly Time { get; init; } = TimeOnly.FromDateTime(DateTime.Now.AddMinutes(5));
    public TimeOnly Until { get; init; } = new(18,0);
    public int Day { get; init; } = 1;
    public MonthEnd MonthEnd { get; init; }
    public DayOfWeek[] Days { get; init; } = Enum.GetValues<DayOfWeek>();
    public int Minutes { get; init; } = 45;
    public string Zone { get; init; } = TimeZoneInfo.Local.Id;
    public bool Enabled { get; init; } = true;
    public bool Sound { get; init; }
    public bool ShowPet { get; init; } = true;
    public string Action { get; init; } = "Reminder";
    public int Priority { get; init; } = 10;
    public Missed Missed { get; init; }
    public DateTimeOffset? Next { get; init; }
    public DateTimeOffset? Last { get; init; }
    public bool Completed { get; init; }
}
public sealed record Snooze(string ReminderId,DateTimeOffset Due);
public enum Resolution { Pending, Done, Skipped, Snoozed }
public sealed record Notice(string SourceId,string Title,string Text,DateTimeOffset At,string Action,int Priority,
    bool Sound,bool ShowPet,EmailMessage? Mail=null)
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public Resolution Result { get; init; }
    public DateTimeOffset? Due { get; init; }
    public string ResolveAction(PetManifest pet) =>
        pet.Actions.FirstOrDefault(x=>x.Key.Equals(Action,StringComparison.OrdinalIgnoreCase) && x.Value.Frames.Count>0).Key
        ?? pet.Actions.Keys.FirstOrDefault(x=>x.Equals("Interaction",StringComparison.OrdinalIgnoreCase)) ?? "Idle";
}

public sealed record AssistantData
{
    public int Version { get; init; } = 1;
    public EmailAccount[] Accounts { get; init; } = [];
    public Dictionary<string,EmailSyncState> Mailboxes { get; init; } = [];
    public Reminder[] Reminders { get; init; } = [];
    public Snooze[] Snoozes { get; init; } = [];
    public Notice[] History { get; init; } = [];
    public AssistantData Append(IEnumerable<Notice> additions) =>
        this with { History=additions.Concat(History).OrderByDescending(x=>x.At).Take(500).ToArray() };
}
