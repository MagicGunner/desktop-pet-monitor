using System.Buffers.Text;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;

public sealed class MailFailure(Connection status,TimeSpan? retry=null) : Exception(status.ToString())
{
    public Connection Status=>status;
    public TimeSpan? Retry=>retry;
}
public interface IAccessToken
{
    Task<string> GetAsync(EmailAccount account,bool refresh,CancellationToken token);
}

public sealed class OAuthClient(HttpClient http,ISecretVault vault) : IAccessToken
{
    const string Microsoft="https://login.microsoftonline.com/common/oauth2/v2.0/";
    static string RandomKey()=>Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    static string Scope(EmailAccount a)=>a.Provider==MailProvider.Gmail?
        "https://www.googleapis.com/auth/gmail.metadata":"offline_access https://graph.microsoft.com/Mail.ReadBasic";

    public static string AuthorizationUrl(EmailAccount a,string redirect,string state,string verifier)
    {
        var args=new Dictionary<string,string>{
            ["client_id"]=a.ClientId,["redirect_uri"]=redirect,["response_type"]="code",["scope"]=Scope(a),
            ["state"]=state,["code_challenge"]=Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"]="S256",["login_hint"]=a.Address
        };
        if(a.Provider==MailProvider.Gmail){args["access_type"]="offline";args["prompt"]="consent";}
        var url=a.Provider==MailProvider.Gmail?"https://accounts.google.com/o/oauth2/v2/auth":Microsoft+"authorize";
        return url+"?"+string.Join("&",args.Select(p=>p.Key+"="+Uri.EscapeDataString(p.Value)));
    }

    public async Task AuthorizeAsync(EmailAccount a,string? googleSecret,CancellationToken token)
    {
        if(a.Provider==MailProvider.Imap || string.IsNullOrWhiteSpace(a.ClientId))throw new MailFailure(Connection.NotConfigured);
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var ct=deadline.Token;
        var verifier=RandomKey();
        var state=RandomKey();
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        string host=a.Provider==MailProvider.Gmail?"127.0.0.1":"localhost";
        string redirect=$"http://{host}:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        Process.Start(new ProcessStartInfo(AuthorizationUrl(a,redirect,state,verifier)){UseShellExecute=true})?.Dispose();
        while(true)
        {
            using var connection=await listener.AcceptTcpClientAsync(ct);
            using var stream=connection.GetStream();
            using var reader=new StreamReader(stream,Encoding.ASCII);
            var line=await reader.ReadLineAsync(ct);
            if(line is not {Length:<16384} || !line.StartsWith("GET /?",StringComparison.Ordinal))continue;
            var query=System.Web.HttpUtility.ParseQueryString(line.Split(' ')[1][2..]);
            if(query["state"]!=state)continue;
            await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nReturn to DesktopPet Monitor to check authorization."u8.ToArray(),ct);
            if(query["code"] is not {Length:>0} code)throw new MailFailure(Connection.Reauthorize);
            await Exchange(a,new(){["grant_type"]="authorization_code",["code"]=code,["redirect_uri"]=redirect,["code_verifier"]=verifier},googleSecret,ct);
            return;
        }
    }

    public async Task<string> GetAsync(EmailAccount a,bool refresh,CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(a.ClientId) || vault.Read(a,"refresh") is not {Length:>0} credential)
            throw new MailFailure(Connection.NotConfigured);
        if(!refresh && long.TryParse(vault.Read(a,"expiry"),out var expires) && expires>DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds()
            && vault.Read(a,"access") is {Length:>0} access)return access;
        return await Exchange(a,new(){["grant_type"]="refresh_token",["refresh_token"]=credential},null,token);
    }

    async Task<string> Exchange(EmailAccount a,Dictionary<string,string> values,string? secret,CancellationToken token)
    {
        bool google=a.Provider==MailProvider.Gmail;
        values["client_id"]=a.ClientId;
        if(google)
        {
            if(string.IsNullOrEmpty(secret))secret=vault.Read(a,"client");
            if(!string.IsNullOrEmpty(secret))values["client_secret"]=secret;
        }
        else values["scope"]=Scope(a);
        using var content=new FormUrlEncodedContent(values);
        using var response=await http.PostAsync(google?"https://oauth2.googleapis.com/token":Microsoft+"token",content,token);
        if((int)response.StatusCode is 400 or 401 or 403)throw new MailFailure(Connection.Reauthorize);
        MailHttp.Check(response);
        using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        var root=doc.RootElement;
        var access=root.GetProperty("access_token").GetString()??throw new MailFailure(Connection.Reauthorize);
        if(root.TryGetProperty("refresh_token",out var refresh))vault.Write(a,"refresh",refresh.GetString());
        else if(values["grant_type"]=="authorization_code")throw new MailFailure(Connection.Reauthorize);
        if(google && !string.IsNullOrEmpty(secret))vault.Write(a,"client",secret);
        vault.Write(a,"access",access);
        vault.Write(a,"expiry",DateTimeOffset.UtcNow.AddSeconds(root.GetProperty("expires_in").GetInt32()).ToUnixTimeSeconds().ToString());
        return access;
    }
}

public sealed class MailHttp(HttpClient http,IAccessToken auth)
{
    public static void Check(HttpResponseMessage response)
    {
        if((int)response.StatusCode==429)
        {
            var retry=response.Headers.RetryAfter;
            throw new MailFailure(Connection.Limited,retry?.Delta ?? (retry?.Date-DateTimeOffset.UtcNow));
        }
        if((int)response.StatusCode is 401 or 403)throw new MailFailure(Connection.Reauthorize);
        response.EnsureSuccessStatusCode();
    }
    public async Task<JsonElement> Get(EmailAccount account,string url,CancellationToken token)
    {
        var uri=new Uri(url);
        var graph=account.Provider==MailProvider.Microsoft;
        if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="" ||
            uri.Host!=(graph?"graph.microsoft.com":"gmail.googleapis.com") ||
            !(graph ? uri.AbsolutePath.StartsWith("/v1.0/me/mailFolders/",StringComparison.OrdinalIgnoreCase) ||
                      uri.AbsolutePath.StartsWith("/v1.0/me/mailFolders(",StringComparison.OrdinalIgnoreCase)
                    : uri.AbsolutePath.StartsWith("/gmail/v1/users/me/",StringComparison.Ordinal)))
            throw new InvalidDataException("Untrusted continuation");
        for(int i=0;;i++)
        {
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);
            req.Headers.Authorization=new("Bearer",await auth.GetAsync(account,i>0,token));
            if(graph)req.Headers.Add("Prefer","IdType=\"ImmutableId\", odata.maxpagesize=200");
            using var response=await http.SendAsync(req,token);
            if(i==0 && response.StatusCode==HttpStatusCode.Unauthorized)continue;
            if(response.StatusCode==HttpStatusCode.Forbidden && (await response.Content.ReadAsStringAsync(token)).Contains("rateLimitExceeded",StringComparison.OrdinalIgnoreCase))
                throw new MailFailure(Connection.Limited);
            Check(response);
            using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            return doc.RootElement.Clone();
        }
    }
}
