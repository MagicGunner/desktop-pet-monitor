using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace DesktopPet.Infrastructure;

public enum TestStage { Latency, Download, Upload }
public readonly record struct NetworkSample(TestStage Stage,double? Value);

public sealed class NetworkDiagnostics(HttpClient http)
{
    const string Origin="https://speed.cloudflare.com";
    public const int DownloadBytes=8*1024*1024, UploadBytes=2*1024*1024;

    public static HttpClient CreateClient()=>new(new HttpClientHandler
    {
        AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.None
    }){ Timeout=Timeout.InfiniteTimeSpan,MaxResponseContentBufferSize=16384 };

    public static (string Label,string Address)[] LocalAddresses()
    {
        var lines=new List<(string,string)>();
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()
            .Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback))
        {
            try
            {
                foreach(var entry in nic.GetIPProperties().UnicastAddresses)
                {
                    var ip=entry.Address;
                    if(IPAddress.IsLoopback(ip)||ip.IsIPv6LinkLocal||ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.IPv6Any))continue;
                    var version=ip.AddressFamily==AddressFamily.InterNetwork?"IPv4":"IPv6";
                    lines.Add(($"{nic.Name}  ·  {version}",ip.ToString()));
                }
            }
            catch(NetworkInformationException){ }
        }
        return lines.Distinct().ToArray();
    }

    public async Task<IPAddress> PublicAddressAsync(CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        using var response=await http.GetAsync(Origin+"/cdn-cgi/trace",timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var text=await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        var line=text.Split('\n').FirstOrDefault(s=>s.StartsWith("ip=",StringComparison.Ordinal));
        if(line!=null&&IPAddress.TryParse(line[3..].Trim(),out var ip))return ip;
        throw new InvalidDataException();
    }

    // Each phase is independent. A failed POST should not discard a valid download.
    public async Task MeasureAsync(IProgress<NetworkSample> results,CancellationToken token)
    {
        foreach(var stage in Enum.GetValues<TestStage>())
        {
            token.ThrowIfCancellationRequested();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            double? value=null;
            try
            {
                if(stage==TestStage.Latency)
                {
                    var samples=new double[3];
                    for(int i=0;i<samples.Length;i++)
                        samples[i]=(await ReceiveAsync(1,timeout.Token).ConfigureAwait(false)).TotalMilliseconds;
                    Array.Sort(samples);
                    value=samples[1];
                }
                else if(stage==TestStage.Download)
                    value=Mbps(DownloadBytes,await ReceiveAsync(DownloadBytes,timeout.Token).ConfigureAwait(false));
                else
                {
                    using var payload=new ByteArrayContent(RandomNumberGenerator.GetBytes(UploadBytes));
                    payload.Headers.ContentType=new("application/octet-stream");
                    var start=Stopwatch.GetTimestamp();
                    using var response=await http.PostAsync(Origin+"/__up",payload,timeout.Token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    value=Mbps(UploadBytes,Stopwatch.GetElapsedTime(start));
                }
            }
            catch(Exception e) when(e is IOException or InvalidDataException or HttpRequestException or OperationCanceledException)
            { token.ThrowIfCancellationRequested(); }
            token.ThrowIfCancellationRequested();
            results.Report(new(stage,value));
        }
    }

    static double Mbps(int bytes,TimeSpan time)=>bytes*8d/1_000_000/Math.Max(time.TotalSeconds,1e-6);

    async Task<TimeSpan> ReceiveAsync(int bytes,CancellationToken token)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,$"{Origin}/__down?bytes={bytes}&nonce={Guid.NewGuid():N}");
        request.Headers.CacheControl=new(){NoCache=true,NoStore=true};
        var buffer=new byte[65536];
        var start=Stopwatch.GetTimestamp();
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength is long length && length!=bytes)throw new InvalidDataException();
        using var stream=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        int total=0;
        while(total<=bytes)
        {
            int read=await stream.ReadAsync(buffer.AsMemory(0,Math.Min(buffer.Length,bytes+1-total)),token).ConfigureAwait(false);
            if(read==0)break;
            total+=read;
        }
        if(total!=bytes)throw new InvalidDataException();
        return Stopwatch.GetElapsedTime(start);
    }
}
