using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

public sealed class ImapProvider(ISecretVault vault,Func<ImapClient>? createClient=null) : IEmailProvider
{
    public MailProvider ProviderId=>MailProvider.Imap;
    public static uint? FirstNew(string? cursor,uint validity)
    {
        var parts=cursor?.Split(':');
        return parts is [var v,var next] && uint.TryParse(v,out var prior) && prior==validity &&
            uint.TryParse(next,out var uid) && uid>0 ? uid:null;
    }
    public async Task<EmailSyncResult> SyncAsync(EmailAccount a,EmailSyncState state,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(a.Host) || vault.Read(a,"password") is not {Length:>0} password)
            throw new MailFailure(Connection.NotConfigured);
        using var client=createClient?.Invoke()??new ImapClient();
        await client.ConnectAsync(a.Host,a.Port,a.StartTls?SecureSocketOptions.StartTls:SecureSocketOptions.SslOnConnect,token);
        try{await client.AuthenticateAsync(a.Address,password,token);}
        catch(AuthenticationException){throw new MailFailure(Connection.Reauthorize);}
        var folder=a.Folder.Equals("INBOX",StringComparison.OrdinalIgnoreCase)?client.Inbox:await client.GetFolderAsync(a.Folder,token);
        await folder.OpenAsync(FolderAccess.ReadOnly,token);
        uint validity=folder.UidValidity;
        uint? start=FirstNew(state.Cursor,validity);
        var next=folder.UidNext?.Id;
        if(next==null)
        {
            var ids=await folder.SearchAsync(SearchQuery.All,token);
            next=ids.Count==0?1:checked(ids.Max(i=>i.Id)+1);
        }
        List<EmailMessage> messages=[];
        if(start is {} begin && begin<next.Value)
        {
            var range=new UniqueIdRange(new UniqueId(begin),new UniqueId(next.Value-1));
            var ids=await folder.SearchAsync(range,SearchQuery.NotDeleted,token);
            foreach(var batch in ids.Chunk(100))
            {
                var request=new FetchRequest(MessageSummaryItems.UniqueId|MessageSummaryItems.Flags|MessageSummaryItems.Envelope|MessageSummaryItems.InternalDate);
                foreach(var row in await folder.FetchAsync(batch,request,token))
                {
                    if(row.UniqueId.Id<begin || row.UniqueId.Id>=next.Value || row.Envelope==null || row.Flags?.HasFlag(MessageFlags.Deleted)==true)continue;
                    var sender=row.Envelope.From.Mailboxes.FirstOrDefault();
                    var uri=new UriBuilder(a.StartTls?"imap":"imaps",a.Host,a.Port){UserName=Uri.EscapeDataString(a.Address),
                        Path=Uri.EscapeDataString(a.Folder)+$";UIDVALIDITY={validity}/;UID={row.UniqueId.Id}"};
                    messages.Add(new($"{validity}:{row.UniqueId.Id}",sender?.Name??"",sender?.Address??"",row.Envelope.Subject??"",
                        row.InternalDate??row.Envelope.Date??DateTimeOffset.UtcNow,row.Flags?.HasFlag(MessageFlags.Seen)==true,uri.Uri.AbsoluteUri,a.Folder));
                }
            }
        }
        var unread=(await folder.SearchAsync(SearchQuery.NotSeen.And(SearchQuery.NotDeleted),token)).Count;
        await client.DisconnectAsync(true,token);
        return new($"{validity}:{next}",unread,messages,start==null);
    }
}
