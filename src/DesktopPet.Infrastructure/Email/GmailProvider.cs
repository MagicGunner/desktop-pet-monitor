using System.Net;
using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

public sealed class GmailProvider(MailHttp api) : IEmailProvider
{
    public MailProvider ProviderId=>MailProvider.Gmail;
    const string Root="https://gmail.googleapis.com/gmail/v1/users/me/";
    static string? Field(JsonElement e,string key)=>e.TryGetProperty(key,out var v)?v.GetString():null;

    public async Task<EmailSyncResult> SyncAsync(EmailAccount a,EmailSyncState state,CancellationToken token)
    {
        Task<JsonElement> Get(string path)=>api.Get(a,Root+path,token);
        async Task<int> Count()
        {
            var labels=await Get("labels/INBOX?fields=messagesUnread");
            return labels.TryGetProperty("messagesUnread",out var n)?n.GetInt32():0;
        }
        async Task<EmailSyncResult> Baseline()
        {
            var profile=await Get("profile");
            if(!string.Equals(Field(profile,"emailAddress"),a.Address,StringComparison.OrdinalIgnoreCase))
                throw new MailFailure(Connection.Reauthorize);
            return new(profile.GetProperty("historyId").GetString()!,await Count(),[],true);
        }
        if(state.Cursor==null)return await Baseline();
        HashSet<string> ids=[];
        string? page=null;
        string cursor;
        do
        {
            JsonElement history;
            try
            {
                history=await Get("history?historyTypes=messageAdded&labelId=INBOX&startHistoryId="+Uri.EscapeDataString(state.Cursor)
                    +(page==null?"":"&pageToken="+Uri.EscapeDataString(page)));
            }
            catch(HttpRequestException ex) when(ex.StatusCode==HttpStatusCode.NotFound){return await Baseline();}
            if(history.TryGetProperty("history",out var entries))
                foreach(var row in entries.EnumerateArray())
                    if(row.TryGetProperty("messagesAdded",out var added))
                        foreach(var m in added.EnumerateArray())ids.Add(m.GetProperty("message").GetProperty("id").GetString()!);
            cursor=history.GetProperty("historyId").GetString()!;
            page=Field(history,"nextPageToken");
        }while(!string.IsNullOrEmpty(page));

        List<EmailMessage> changes=[];
        foreach(var id in ids)
        {
            JsonElement msg;
            try{msg=await Get($"messages/{Uri.EscapeDataString(id)}?format=metadata&metadataHeaders=From&metadataHeaders=Subject&fields=id,internalDate,labelIds,payload/headers");}
            catch(HttpRequestException ex) when(ex.StatusCode==HttpStatusCode.NotFound){continue;}
            var labels=msg.GetProperty("labelIds").EnumerateArray().Select(x=>x.GetString()).ToArray();
            if(!labels.Contains("INBOX") || labels.Any(x=>x is "TRASH" or "SENT" or "SPAM"))continue;
            string Header(string name)
            {
                foreach(var h in msg.GetProperty("payload").GetProperty("headers").EnumerateArray())
                    if(string.Equals(Field(h,"name"),name,StringComparison.OrdinalIgnoreCase))return Field(h,"value")??"";
                return "";
            }
            MimeKit.MailboxAddress.TryParse(Header("From"),out var sender);
            changes.Add(new(id,sender?.Name??"",sender?.Address??Header("From"),Header("Subject"),
                DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(Field(msg,"internalDate")!)),!labels.Contains("UNREAD"),
                $"https://mail.google.com/mail/u/?authuser={Uri.EscapeDataString(a.Address)}#inbox/{Uri.EscapeDataString(id)}"));
        }
        return new(cursor,await Count(),changes);
    }
}
