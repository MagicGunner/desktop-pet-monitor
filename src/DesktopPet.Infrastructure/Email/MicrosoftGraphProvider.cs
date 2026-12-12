using System.Net;
using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

public sealed class MicrosoftGraphProvider(MailHttp api) : IEmailProvider
{
    public MailProvider ProviderId=>MailProvider.Microsoft;
    const string Inbox="https://graph.microsoft.com/v1.0/me/mailFolders/inbox";
    const string Initial=Inbox+"/messages/delta?changeType=created&$select=id,from,subject,receivedDateTime,isRead,webLink";
    static string? Field(JsonElement e,string key)=>e.TryGetProperty(key,out var v)?v.GetString():null;
    public async Task<EmailSyncResult> SyncAsync(EmailAccount a,EmailSyncState state,CancellationToken token)
    {
        bool reset=state.Cursor==null;
        string url=state.Cursor??Initial;
        Dictionary<string,EmailMessage> messages=[];
        while(true)
        {
            JsonElement page;
            try{page=await api.Get(a,url,token);}
            catch(HttpRequestException ex) when(!reset && ex.StatusCode==HttpStatusCode.Gone)
            {
                reset=true;
                messages.Clear();
                url=Initial;
                continue;
            }
            // Don't retain inbox contents while walking the initial delta.
            if(!reset)
                foreach(var m in page.GetProperty("value").EnumerateArray())
                {
                    var id=m.GetProperty("id").GetString()!;
                    if(m.TryGetProperty("@removed",out _)){messages.Remove(id);continue;}
                    if(!m.TryGetProperty("receivedDateTime",out var received))continue;
                    string name="",address="";
                    if(m.TryGetProperty("from",out var from) && from.ValueKind==JsonValueKind.Object &&
                        from.TryGetProperty("emailAddress",out var sender))
                    {
                        name=Field(sender,"name")??"";
                        address=Field(sender,"address")??"";
                    }
                    messages[id]=new(id,name,address,Field(m,"subject")??"",received.GetDateTimeOffset(),
                        m.TryGetProperty("isRead",out var read) && read.GetBoolean(),Field(m,"webLink")??"");
                }
            if(Field(page,"@odata.nextLink") is {} link){url=link;continue;}
            var delta=page.GetProperty("@odata.deltaLink").GetString()??throw new InvalidDataException();
            var count=await api.Get(a,Inbox+"?$select=unreadItemCount",token);
            return new(delta,count.GetProperty("unreadItemCount").GetInt32(),messages.Values.ToArray(),reset);
        }
    }
}
