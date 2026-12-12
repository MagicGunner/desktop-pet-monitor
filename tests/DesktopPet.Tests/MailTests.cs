using System.Net;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;
public partial class MailTests
{
    sealed class Vault : ISecretVault
    {
        public Dictionary<string,string?> Keys=new();
        public string? Read(EmailAccount a,string slot)=>Keys.GetValueOrDefault(slot);
        public void Write(EmailAccount a,string slot,string? value)=>Keys[slot]=value;
    }
    sealed class Mock(Func<HttpRequestMessage,string> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            var result=send(request);
            return Task.FromResult(int.TryParse(result,out var code)?new HttpResponseMessage((HttpStatusCode)code):
                new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(result)});
        }
    }
    static MailHttp Api(Func<HttpRequestMessage,string> response)
    {
        var vault=new Vault();
        vault.Keys["refresh"]="fixture";
        var client=new HttpClient(new Mock(r=>r.Method==HttpMethod.Post?
            """{"access_token":"local","expires_in":3600}""":response(r)));
        return new(client,new OAuthClient(client,vault));
    }
    static EmailAccount Account=>new(){Address="reader@example.test",ClientId="desktop"};
    [Fact] public async Task GmailCursorPaginationAndRemovedMessage()
    {
        int loads=0;
        var gmail=new GmailProvider(Api(r=>{
            var path=r.RequestUri!.PathAndQuery;
            if(path.Contains("profile"))return """{"emailAddress":"reader@example.test","historyId":"12"}""";
            if(path.Contains("labels/"))return """{"messagesUnread":3}""";
            if(path.Contains("pageToken=more"))return """{"historyId":"14","history":[{"messagesAdded":[{"message":{"id":"A"}},{"message":{"id":"B"}}]}]}""";
            if(path.Contains("startHistoryId=12"))return """{"historyId":"13","nextPageToken":"more","history":[{"messagesAdded":[{"message":{"id":"A"}}]}]}""";
            if(path.Contains("messages/B"))return "404";
            Assert.Contains("format=metadata",path);
            loads++;
            return """{"labelIds":["INBOX","UNREAD"],"internalDate":"12345","payload":{"headers":[{"name":"From","value":"Jo <j@example.test>"},{"name":"Subject","value":"Review"}]}}""";
        }));
        var first=await gmail.SyncAsync(Account,new(),default);
        Assert.Empty(first.Changes);
        Assert.Equal(3,first.Unread);
        var next=await gmail.SyncAsync(Account,new(){Cursor=first.Cursor},default);
        Assert.Equal("14",next.Cursor);
        Assert.Equal("j@example.test",Assert.Single(next.Changes).SenderAddress);
        Assert.Equal(1,loads);
    }

    [Fact] public async Task ExpiryChallengeAndRefresh()
    {
        int count=0;
        var vault=new Vault();
        var client=new HttpClient(new Mock(r=>{
            if(r.Method==HttpMethod.Post)
            {
                count++;
                return """{"access_token":"local","expires_in":3600,"refresh_token":"rotated"}""";
            }
            return count<2?"401":"{}";
        }));
        var oauth=new OAuthClient(client,vault);
        Assert.Equal(Connection.NotConfigured,(await Assert.ThrowsAsync<MailFailure>(()=>oauth.GetAsync(Account,false,default))).Status);
        vault.Keys["refresh"]="fixture";
        var url=OAuthClient.AuthorizationUrl(Account,"http://localhost:3000/","state","private-verifier");
        Assert.Contains("S256",url);
        Assert.DoesNotContain("private-verifier",url);
        Assert.Contains("gmail.metadata",url);
        await new MailHttp(client,oauth).Get(Account,"https://gmail.googleapis.com/gmail/v1/users/me/profile",default);
        Assert.Equal(2,count);
        Assert.Equal("rotated",vault.Keys["refresh"]);
    }

    [Fact] public void WindowsSecretBoundToServer()
    {
        if(!OperatingSystem.IsWindows())return;
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var v=new SecretVault(new(root.FullName));
            v.Write(Account,"password","local-only");
            var a=Account;
            v.Write(a,"password","test data");
            Assert.Equal("test data",v.Read(a,"password"));
            Assert.Null(v.Read(a with {Host="changed.test"},"password"));
            v.Write(a,"password",null);
            Assert.Null(v.Read(a,"password"));
        }
        finally{root.Delete(true);}
    }
}
