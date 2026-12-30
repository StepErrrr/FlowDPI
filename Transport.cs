using System.Net;
using System.Net.Security;
using System.Net.Sockets;
namespace Flow;

record Transport(bool? Tcp, bool? Tls)
{
    public static async Task<bool> UdpLoopback(CancellationToken cancel)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(3000);
        try {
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
        catch(SocketException) { return false; }
        catch(OperationCanceledException) when (!cancel.IsCancellationRequested) { return false; }
    }
    public static async Task<bool> Resolve(string host, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(4000);
        try { return (await Dns.GetHostAddressesAsync(host, limit.Token)).Length != 0; }
        catch (Exception) when (!cancel.IsCancellationRequested) { return false; }
    }
    public static async Task<Transport> Test(string host, int port, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(6000);
        bool connected = false;
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(host, port, limit.Token);
            connected = true;
#if FLOW_TESTS
            using var tls = new SslStream(tcp.GetStream(),false,Lab.Validate);
#else
            using var tls = new SslStream(tcp.GetStream());
#endif
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, limit.Token);
            return new(true, tls.IsAuthenticated && tls.IsEncrypted);
        }
        catch (Exception) when (!cancel.IsCancellationRequested) { return new(connected, connected ? false : null); }
    }
    public static async Task<bool?> Quic(CancellationToken cancel)
    {
        if (!System.Net.Quic.QuicConnection.IsSupported) return null;
        try
        {
#if FLOW_TESTS
            var http=Lab.Client;
            var url=Lab.Base.Replace("127.0.0.1","localhost")+"/quic";
#else
            using var http = new HttpClient(new SocketsHttpHandler { UseProxy=false, AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(6) };
            var url = "https://www.youtube.com/";
#endif
            using var request = new HttpRequestMessage(HttpMethod.Head, url)
            {
                Version = HttpVersion.Version30,
                VersionPolicy = HttpVersionPolicy.RequestVersionExact
            };
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
            return response.Version.Major == 3;
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancel.IsCancellationRequested)
        {
#if FLOW_TESTS
            Console.WriteLine($"QUIC {e.GetType().Name} {e.InnerException?.GetType().Name} {e.InnerException?.HResult:X8}");
#endif
            return false;
        }
    }
}
