using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;
public partial class MailTests
{
    [Fact] public async Task GraphUsesOpaqueLinksAndImmutableIds()
    {
        const string inbox="https://graph.microsoft.com/v1.0/me/mailfolders('opaque-id')/messages/delta?";
        var a=Account with {Provider=MailProvider.Microsoft};
        var graph=new MicrosoftGraphProvider(Api(req=>{
            Assert.Contains("ImmutableId",string.Join("",req.Headers.GetValues("Prefer")));
            var url=req.RequestUri!.AbsoluteUri;
            if(url.Contains("unreadItemCount"))return """{"unreadItemCount":6}""";
            if(url.EndsWith("old"))return "410";
            if(url.EndsWith("first"))return $$$"""{"value":[],"@odata.nextLink":"{{{inbox}}}next"}""";
            if(url.EndsWith("next"))return $$$"""{"value":[{"id":"A","subject":"Meeting","receivedDateTime":"2026-11-10T14:00:00Z","isRead":false},{"id":"B","@removed":{}}],"@odata.deltaLink":"{{{inbox}}}second"}""";
            Assert.Contains("changeType=created",url);
            return $$$"""{"value":[{"id":"old"}],"@odata.deltaLink":"{{{inbox}}}first"}""";
        }));
        var reset=await graph.SyncAsync(a,new(){Cursor=inbox+"old"},default);
        Assert.True(reset.Reset);
        Assert.Empty(reset.Changes);
        var delta=await graph.SyncAsync(a,new(){Cursor=reset.Cursor},default);
        Assert.Equal("Meeting",Assert.Single(delta.Changes).Subject);
        Assert.Equal(6,delta.Unread);
        Assert.Equal(inbox+"second",delta.Cursor);
        await Assert.ThrowsAsync<InvalidDataException>(()=>graph.SyncAsync(a,new(){Cursor="https://example.test/steal"},default));
    }
}
