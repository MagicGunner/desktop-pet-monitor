using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using MailKit.Net.Imap;

namespace DesktopPet.Tests;
public partial class MailTests
{
    [Fact]
    public async Task EncryptedImapUsesExamineAndEnvelopeOnly()
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct=timeout.Token;
        using var rsa=RSA.Create(2048);
        var req=new CertificateRequest("CN=localhost",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        using var temporary=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddHours(-1),DateTimeOffset.UtcNow.AddHours(1));
        using var cert=X509CertificateLoader.LoadPkcs12(temporary.Export(X509ContentType.Pfx),null);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var account=Account with {Provider=MailProvider.Imap,Host="127.0.0.1",Port=((IPEndPoint)listener.LocalEndpoint).Port};
        var vault=new Vault();
        vault.Write(account,"password","fixture");
        var server=Respond();
        var provider=new ImapProvider(vault,()=>new ImapClient{
            ServerCertificateValidationCallback=(_,peer,_,_)=>peer!=null && peer.GetCertHashString()==cert.GetCertHashString()
        });
        try
        {
            var result=await provider.SyncAsync(account,new(){Cursor="15:2"},ct);
            Assert.Equal("15:3",result.Cursor);
            Assert.Equal(1,result.Unread);
            Assert.Equal("Review",Assert.Single(result.Changes).Subject);
            Assert.Equal("15:2",result.Changes[0].MessageId);
        }
        finally{await server;}

        async Task Respond()
        {
            using var socket=await listener.AcceptTcpClientAsync(ct);
            using var stream=new SslStream(socket.GetStream());
            await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert},ct);
            using var reader=new StreamReader(stream,Encoding.ASCII);
            using var writer=new StreamWriter(stream,Encoding.ASCII){NewLine="\r\n",AutoFlush=true};
            await writer.WriteLineAsync("* OK [CAPABILITY IMAP4rev1] ready");
            bool examined=false;
            while(await reader.ReadLineAsync(ct) is {} line)
            {
                var tag=line.Split(' ')[0];
                string cmd=line[(tag.Length+1)..];
                Assert.DoesNotContain("BODY",cmd);
                switch(cmd)
                {
                    case "CAPABILITY":await writer.WriteLineAsync("* CAPABILITY IMAP4rev1");break;
                    case var _ when cmd.StartsWith("LOGIN "):break;
                    case var _ when cmd.StartsWith("LIST "):
                        await writer.WriteLineAsync(cmd.Contains("INBOX",StringComparison.OrdinalIgnoreCase)?
                            "* LIST () \"/\" \"INBOX\"":"* LIST (\\Noselect) \"/\" \"\"");
                        break;
                    case var _ when cmd.StartsWith("EXAMINE "):
                        examined=true;
                        await writer.WriteLineAsync("* FLAGS (\\Seen \\Deleted)\r\n* 2 EXISTS\r\n* OK [UIDVALIDITY 15] valid\r\n* OK [UIDNEXT 3] next");
                        break;
                    case var _ when cmd.StartsWith("UID SEARCH "):
                        Assert.True(examined);
                        await writer.WriteLineAsync("* SEARCH 2");
                        break;
                    case var _ when cmd.StartsWith("UID FETCH "):
                        Assert.Contains("ENVELOPE",cmd);
                        await writer.WriteLineAsync("* 2 FETCH (UID 2 FLAGS () INTERNALDATE \"12-Dec-2026 11:00:00 +0800\" ENVELOPE (NIL \"Review\" ((\"Lin\" NIL \"lin\" \"example.test\")) NIL NIL NIL NIL NIL NIL \"<sample@example.test>\"))");
                        break;
                    case "LOGOUT":
                        await writer.WriteLineAsync("* BYE\r\n"+tag+" OK logout");
                        return;
                    default:throw new InvalidOperationException(cmd.Split(' ')[0]);
                }
                await writer.WriteLineAsync(tag+(cmd.StartsWith("EXAMINE ")?" OK [READ-ONLY] ready":" OK done"));
            }
        }
    }
}
