#if NATIVE_KIT
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
namespace Flow;

// Only observe the probe's own TLS record framing. No packet or handshake body storage.
sealed class YouTubeTrace(CancellationToken session=default)
{
    public DateTime StartedUtc {get;}=DateTime.UtcNow;
    public DateTime EndedUtc {get;private set;}
    public bool SessionValid {get;private set;}=true;
    internal const string Host="www.youtube.com";
    static readonly byte[] salt=RandomNumberGenerator.GetBytes(32);
    static string Tag(IPAddress ip)=>Convert.ToHexString(HMACSHA256.HashData(salt,ip.GetAddressBytes()))[..16];
    public string Step {get;private set;}="DNS";
    public string? Failure {get;private set;}
    public string[] Answers {get;private set;}=[];
    public string? Selected {get;private set;}
    public string? LocalRoute {get;private set;}
    public Dictionary<string,long> Milliseconds {get;}=new();
    public string? Protocol {get;private set;}
    public int? HttpStatus {get;private set;}
    public bool ClientHelloWritten {get;private set;}
    public int? FirstRecordType {get;private set;}
    public bool ServerHelloSeen {get;private set;}
    public long HandshakeReadBytes {get;private set;}
    public bool Eof {get;private set;}
    public string TargetHost=>Host;

    sealed class Meter(Socket socket, YouTubeTrace trace):NetworkStream(socket,false)
    {
        public bool Active=true;
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,CancellationToken cancel=default){
            bool hello=Active&&buffer.Length>=6&&buffer.Span[0]==22&&buffer.Span[5]==1;
            await base.WriteAsync(buffer,cancel).ConfigureAwait(false);
            if(hello)trace.ClientHelloWritten=true;
        }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancel=default){
            int n=await base.ReadAsync(buffer,cancel).ConfigureAwait(false);
            if(Active&&buffer.Length!=0){
                if(n==0)trace.Eof=true;
                else{
                    trace.FirstRecordType??=buffer.Span[0];
                    int pos=5-(int)trace.HandshakeReadBytes;
                    if(trace.FirstRecordType==22&&pos>=0&&pos<n)trace.ServerHelloSeen=buffer.Span[pos]==2;
                    trace.HandshakeReadBytes+=n;
                }
            }
            return n;
        }
    }
    readonly Stopwatch clock=new();
    CancellationTokenSource? timeout;
    CancellationToken Begin(string step,int ms){
        if(timeout!=null){Milliseconds[Step]=clock.ElapsedMilliseconds;timeout.Dispose();}
        Step=step;clock.Restart();timeout=CancellationTokenSource.CreateLinkedTokenSource(session);timeout.CancelAfter(ms);return timeout.Token;
    }
    internal static string Reason(Exception e){
        for(Exception? inner=e;inner!=null;inner=inner.InnerException)
            if(inner is SocketException se)return "Socket."+se.SocketErrorCode;
        return e switch{
            OperationCanceledException=>"Timeout",
            AuthenticationException=>"Authentication."+e.GetBaseException().HResult.ToString("X8"),
            _=>e.GetType().Name
        };
    }
    internal static IPAddress[] Candidates(IEnumerable<IPAddress> answers)=>
        answers.Where(a=>a.AddressFamily==AddressFamily.InterNetwork).Distinct().Take(16).ToArray();

    internal static async Task<List<YouTubeTrace>> RunAll(Func<bool> valid,CancellationToken cancel){
        var dns=new YouTubeTrace(cancel);
        IPAddress[] all;
        try{
            all=await Dns.GetHostAddressesAsync(Host,AddressFamily.InterNetwork,dns.Begin("DNS",4000));
            dns.Answers=all.Distinct().Select(Tag).ToArray();
        }catch(Exception e){dns.Failure=Reason(e);return [dns];}
        finally{dns.Finish();}
        var ips=Candidates(all);
        if(ips.Length==0){dns.Failure="NoIPv4";return [dns];}
        var results=new List<YouTubeTrace>();
        foreach(var group in ips.Chunk(3)){
            if(!valid()){dns.SessionValid=false;results.Add(dns);break;}
            var traces=await Task.WhenAll(group.Select(async ip=>{
                var trace=new YouTubeTrace(cancel){Answers=dns.Answers,Selected=Tag(ip)};
                trace.Milliseconds["DNS"]=dns.Milliseconds["DNS"];
                await trace.Run(ip);
                return trace;
            }));
            bool stable=valid();
            foreach(var trace in traces){
                trace.SessionValid=stable;
                results.Add(trace);
            }
            if(!stable||traces.Any(t=>t.Failure=="UnexpectedRoute"))break;
        }
        return results;
    }
    internal static bool Public(IPAddress ip)=>ip.AddressFamily==AddressFamily.InterNetwork&&!(ip.GetAddressBytes() is [0 or 10 or 127 or >=224,_,_,_] or [169,254,_,_] or [192,168,_,_] or [172,>=16 and <=31,_,_] or [198,18 or 19,_,_] or [100,>=64 and <=127,_,_]);
    async Task Run(IPAddress ip){
        try{
            if(!Public(ip)){
                Failure="UnexpectedAddress";return;
            }
            await Connect(ip,443,9000);
        }catch(Exception e){Failure=Reason(e);}
        finally{Finish();}
    }
    void Finish(){
        EndedUtc=DateTime.UtcNow;
        if(session.IsCancellationRequested){SessionValid=false;Failure="Cancelled";}
        Milliseconds[Step]=clock.ElapsedMilliseconds;
        timeout?.Dispose();timeout=null;
    }
    async Task Connect(IPAddress ip,int port,int tlsMs){
        using var tcp=new TcpClient(AddressFamily.InterNetwork);
        await tcp.ConnectAsync(ip,port,Begin("TCP",5000));
        Begin("local route",2000);
        var route=LinkCheck.PathFor(((IPEndPoint)tcp.Client.LocalEndPoint!).Address);
        LocalRoute=route.ToString();
#if FLOW_TESTS
        if(route!=SocketPath.Loopback)throw new InvalidOperationException();
#else
        if(route!=SocketPath.Other){Failure="UnexpectedRoute";return;}
#endif
        using var net=new Meter(tcp.Client,this);
        using var tls=new SslStream(net,false);
        await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost=Host},Begin("TLS",tlsMs));
        net.Active=false;
        Protocol=tls.SslProtocol.ToString();
        var token=Begin("HTTPS",6000);
        await tls.WriteAsync(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: "+Host+"\r\nConnection: close\r\n\r\n"),token);
        byte[] prefix=new byte[13];
        await tls.ReadExactlyAsync(prefix,token);
        if(!prefix.AsSpan(0,7).SequenceEqual("HTTP/1."u8)||!int.TryParse(Encoding.ASCII.GetString(prefix,9,3),out int code)||code is <100 or >599)
            Failure="InvalidStatus";
        else HttpStatus=code;
    }
#if FLOW_TESTS
    internal async Task LocalTest(bool alert){
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        if(session.IsCancellationRequested){
            try{await Connect(IPAddress.Loopback,((IPEndPoint)server.LocalEndpoint).Port,1000);}
            catch(OperationCanceledException){}finally{Finish();}
            return;
        }
        var connect=Connect(IPAddress.Loopback,((IPEndPoint)server.LocalEndpoint).Port,1000);
        using var peer=await server.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(3));
        byte[] header=new byte[6];
        using var limit=new CancellationTokenSource(3000);
        await peer.GetStream().ReadExactlyAsync(header,limit.Token);
        if(header[0]!=22||header[5]!=1)throw new InvalidDataException();
        if(alert)await peer.GetStream().WriteAsync(new byte[]{21,3,3,0,2,2,40},limit.Token);
        try{await connect;}catch(Exception e){Failure=Reason(e);}
        finally{Finish();}
    }
#endif
}
#endif
