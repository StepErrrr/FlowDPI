using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
namespace Flow;

// Test assembly only. All remote endpoints are replaced with a single local TLS listener.
static class Lab
{
    static WebApplication? site;
    static X509Certificate2 certificate=null!;
    public static HttpClient Client {get;private set;}=null!;
    public static string Base {get;private set;}="";
    public static bool FailGateway;
    internal static int OEmbedStatus;
    internal static int HelloDelay,WebDelay;
    public static int FailNext;
    public static bool Validate(object _,X509Certificate? peer,X509Chain? chain,SslPolicyErrors errors)=>
        peer!=null && (errors & ~SslPolicyErrors.RemoteCertificateChainErrors)==0 &&
        CryptographicOperations.FixedTimeEquals(peer.GetRawCertData(),certificate.RawData);
    public static Task<Transport> Tls(CancellationToken t)=>Transport.Test("127.0.0.1",new Uri(Base).Port,t);
    public static async Task Start(){
        using var key=RSA.Create(2048);
        var req=new CertificateRequest("CN=localhost",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        var san=new SubjectAlternativeNameBuilder();san.AddIpAddress(IPAddress.Loopback);san.AddDnsName("localhost");req.CertificateExtensions.Add(san.Build());
        using var temp=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddHours(1));
        byte[] pfx=temp.Export(X509ContentType.Pfx);
        try{certificate=X509CertificateLoader.LoadPkcs12(pfx,null,X509KeyStorageFlags.UserKeySet);}
        finally{CryptographicOperations.ZeroMemory(pfx);}
        var b=WebApplication.CreateSlimBuilder();
        b.Logging.ClearProviders();
        b.Configuration.Sources.Clear();
        bool h3=System.Net.Quic.QuicListener.IsSupported;
        int port=0;
        if(h3){
            using var selection=new TcpListener(IPAddress.Loopback,0);
            selection.Start();port=((IPEndPoint)selection.LocalEndpoint).Port;
        }
        b.WebHost.ConfigureKestrel(k=>k.Listen(IPAddress.Loopback,port,listen=>{
            listen.Protocols=h3?HttpProtocols.Http1AndHttp2AndHttp3:HttpProtocols.Http1AndHttp2;
            listen.UseHttps(certificate);
        }));
        site=b.Build();
        site.UseWebSockets();
        site.Run(async ctx=>{
            string path=ctx.Request.Path.Value!;
            if(path=="/ws"&&ctx.WebSockets.IsWebSocketRequest){
                if(HelloDelay>0)await Task.Delay(HelloDelay,ctx.RequestAborted);
                using var socket=await ctx.WebSockets.AcceptWebSocketAsync();
                await socket.SendAsync("{\"op\":10}"u8.ToArray(),System.Net.WebSockets.WebSocketMessageType.Text,true,ctx.RequestAborted);
                await socket.CloseOutputAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure,"",ctx.RequestAborted);
            }else if(path=="/media"){
                ctx.Response.ContentType="video/mp4";
                var data=new byte[32768];"ftyp"u8.CopyTo(data.AsSpan(4));
                await ctx.Response.Body.WriteAsync(data);
            }else if(path.Contains("/gateway")){
                if(FailGateway||Interlocked.Decrement(ref FailNext)>=0){ctx.Response.StatusCode=503;return;}
                await ctx.Response.WriteAsync("{\"url\":\"wss://localhost\"}");
            }else if(path=="/status")await ctx.Response.WriteAsync("{\"status\":{\"indicator\":\"none\"}}");
            else if(path.Contains("oembed")){
                if(WebDelay>0)await Task.Delay(WebDelay,ctx.RequestAborted);
                if(OEmbedStatus!=0){ctx.Response.StatusCode=OEmbedStatus;return;}
                await ctx.Response.WriteAsync("{\"type\":\"video\"}");
            }
            else if(path.Contains("ytimg")){
                ctx.Response.ContentType="image/jpeg";
                await ctx.Response.Body.WriteAsync(new byte[]{255,216,255,217});
            }else await ctx.Response.WriteAsync("local test endpoint");
        });
        await site.StartAsync();
        Base=site.Urls.Single();
        if(new Uri(Base).Host!="127.0.0.1")throw new InvalidOperationException();
        Client=new HttpClient(new SocketsHttpHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false,PooledConnectionLifetime=TimeSpan.Zero,
            SslOptions=new(){RemoteCertificateValidationCallback=Validate}}){Timeout=TimeSpan.FromSeconds(4),MaxResponseContentBufferSize=65536};
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("FlowDPI-Lab/0.9.2");
    }
    public static async Task Stop(){
        Client.Dispose();
        if(site!=null){await site.StopAsync();await site.DisposeAsync();}
        certificate.Dispose();
    }
    public static async Task<bool> Echo(){
        using var limit=new CancellationTokenSource(3000);
        using var server=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var client=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        client.Connect((IPEndPoint)server.Client.LocalEndPoint!);
        var nonce=RandomNumberGenerator.GetBytes(16);
        await client.SendAsync(nonce,limit.Token);
        var req=await server.ReceiveAsync(limit.Token);
        if(!req.RemoteEndPoint.Equals(client.Client.LocalEndPoint))return false;
        await server.SendAsync(req.Buffer,req.RemoteEndPoint,limit.Token);
        return (await client.ReceiveAsync(limit.Token)).Buffer.SequenceEqual(nonce);
    }
}
