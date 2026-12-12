using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.Tests;
public partial class MailTests
{
    [Fact] public async Task ImapRequiresAuthorizationAndResetsOnUidValidityChange()
    {
        Assert.Null(ImapProvider.FirstNew(null,8));
        Assert.Null(ImapProvider.FirstNew("7:456",8));
        Assert.Equal(456u,ImapProvider.FirstNew("8:456",8));
        var imap=new ImapProvider(new Vault());
        Assert.Equal(Connection.NotConfigured,(await Assert.ThrowsAsync<MailFailure>(()=>imap.SyncAsync(
            Account with {Provider=MailProvider.Imap,Host="imap.example.test"},new(),default))).Status);
    }
}
