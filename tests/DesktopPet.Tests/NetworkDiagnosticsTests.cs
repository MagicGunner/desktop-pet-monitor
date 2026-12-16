using DesktopPet.Infrastructure;
using System.Net;

namespace DesktopPet.Tests;

public class NetworkDiagnosticsTests
{
    sealed class Stub(Func<HttpRequestMessage,HttpResponseMessage> send):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Assert.Equal("speed.cloudflare.com",request.RequestUri?.Host);
            return Task.FromResult(send(request));
        }
    }

    sealed class Results:IProgress<NetworkSample>
    {
        public List<NetworkSample> Values {get;}=[];
        public void Report(NetworkSample value)=>Values.Add(value);
    }

    [Theory]
    [InlineData("203.0.113.54")]
    [InlineData("2001:db8::ab")]
    public async Task PublicIpReadsOnlyAddress(string ip)
    {
        using var http=new HttpClient(new Stub(request=>
        {
            Assert.Equal("/cdn-cgi/trace",request.RequestUri!.AbsolutePath);
            return new(HttpStatusCode.OK){Content=new StringContent($"loc=xx\nip={ip}\r\nts=1234")};
        }));
        var value=await new NetworkDiagnostics(http).PublicAddressAsync(default);
        Assert.Equal(IPAddress.Parse(ip),value);
    }

    [Fact] public async Task PublicIpRejectsInvalidTrace()
    {
        using var http=new HttpClient(new Stub(_=>new(HttpStatusCode.OK){Content=new StringContent("ip=wrong")}));
        await Assert.ThrowsAsync<InvalidDataException>(()=>new NetworkDiagnostics(http).PublicAddressAsync(default));
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    public async Task TestValidatesBodySizeAndRetainsIndependentResults(bool validBody,bool allowUpload)
    {
        var calls=0;
        using var http=new HttpClient(new Stub(request=>
        {
            calls++;
            var url=request.RequestUri!;
            if(request.Method==HttpMethod.Post)
            {
                Assert.Equal("/__up",url.AbsolutePath);
                Assert.Equal(NetworkDiagnostics.UploadBytes,request.Content!.Headers.ContentLength);
                return new(allowUpload?HttpStatusCode.OK:HttpStatusCode.ServiceUnavailable);
            }
            Assert.Equal("/__down",url.AbsolutePath);
            Assert.True(request.Headers.CacheControl?.NoCache);
            int bytes=calls<=3?1:NetworkDiagnostics.DownloadBytes;
            Assert.Contains($"bytes={bytes}&",url.Query);
            return new(HttpStatusCode.OK){Content=new ByteArrayContent(new byte[validBody||calls<=3?bytes:3])};
        }));
        var results=new Results();
        var test=new NetworkDiagnostics(http);
        Assert.Equal(0,calls);
        await test.MeasureAsync(results,default);
        Assert.Equal(5,calls);
        Assert.Equal(Enum.GetValues<TestStage>(),results.Values.Select(v=>v.Stage));
        Assert.True(results.Values[0].Value>=0);
        Assert.Equal(validBody,results.Values[1].Value>0);
        Assert.Equal(allowUpload,results.Values[2].Value>0);
        if(!validBody)Assert.Null(results.Values[1].Value);
        if(!allowUpload)Assert.Null(results.Values[2].Value);
    }

    [Fact] public async Task CancellationStopsRequests()
    {
        using var stop=new CancellationTokenSource();
        int count=0;
        using var http=new HttpClient(new Stub(_=>
        {
            count++;
            stop.Cancel();
            return new(HttpStatusCode.OK){Content=new ByteArrayContent([0])};
        }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new NetworkDiagnostics(http).MeasureAsync(new Results(),stop.Token));
        Assert.Equal(1,count);
    }
}
