using System.Net;
using System.Net.Sockets;
using System.Text.Json.Serialization;
namespace Flow;

enum Origin { Comparison, Diagnostic, Edge, Chrome, Benchmark }
enum Target { Control, Discord, YouTube }
enum Failure { None, Dns, AddressChanged, Tcp, Proxy, Tls, Http, Redirect, Auth, Denied, RateLimit, Server, RouteLost }
record Reading(DateTime At,string Network,Guid Run,int Round,Target Destination,string Profile,
    bool Dns,bool? Tcp,bool? Tls,int? Http,bool Timeout,Failure Error,int Ms,bool? RouteVerified,double Confidence,Origin Source=Origin.Comparison,bool? Acknowledged=null,TunnelState TunnelStatus=TunnelState.Unknown,SocketPath Outbound=SocketPath.Unknown)
{
    public bool Ok=>Error==Failure.None&&!Timeout&&Http is >=200 and <300&&Tls==true&&Tcp==true&&Dns&&
        (Profile=="baseline"?RouteVerified==null:RouteVerified==true);
    public string Mode=>Profile=="baseline"?"Direct":"SOCKS5";
    public string? Engine=>Profile=="baseline"?null:ByeDpi.Id;
    public bool Valid()=>Network?.Length==16&&Network.All(Uri.IsHexDigit)&&Run!=Guid.Empty&&Round is >=0 and <=6&&
        Enum.IsDefined(TunnelStatus)&&Enum.IsDefined(Outbound)&&Enum.IsDefined(Source)&&Enum.IsDefined(Destination)&&Enum.IsDefined(Error)&&Profile is "standard" or "compact8" or "record-sni" or "record-first" or "baseline"&&
        Ms is >=0 and <=180000&&Confidence is >=0 and <=1&&Http is null or >=100 and <=599&&
        (Http==null||Tls==true)&&(Tls==null||Tcp==true)&&(Tcp==null||Dns)&&
        (Error!=Failure.None||Ok)&&(Profile=="baseline"?RouteVerified==null:RouteVerified!=null);
}

// This fixed set deliberately has no user-supplied target, command or certificate override.
sealed class Validation(string network)
{
    readonly TunnelState context=LinkCheck.State();
    readonly Guid run=Guid.NewGuid();
    readonly Dictionary<Target,IPAddress> addresses=new();
    readonly List<Reading> rows=[];
    public static string Host(Target target)=>target switch{
        Target.Control=>"www.microsoft.com",Target.Discord=>"discord.com",Target.YouTube=>"www.youtube.com",
        _=>throw new ArgumentOutOfRangeException(nameof(target))
    };
    public static Failure Classify(int status)=>status switch{
        >=200 and <300=>Failure.None,>=300 and <400=>Failure.Redirect,
        401 or 407=>Failure.Auth,403 or 451=>Failure.Denied,429=>Failure.RateLimit,>=500=>Failure.Server,_=>Failure.Http
    };
    public static double Support(int n,int successes)=>n==0?0:Math.Max(successes,n-successes)/(n+4d);

    static async Task Tunnel(NetworkStream stream,IPEndPoint remote,CancellationToken t){
        await stream.WriteAsync(new byte[]{5,1,0},t);
        byte[] response=new byte[10];
        await stream.ReadExactlyAsync(response.AsMemory(0,2),t);
        if(response[0]!=5||response[1]!=0)throw new IOException();
        byte[] request=[5,1,0,1,..remote.Address.GetAddressBytes(),(byte)(remote.Port>>8),(byte)remote.Port];
        await stream.WriteAsync(request,t);
        await stream.ReadExactlyAsync(response,t);
        if(response[0]!=5||response[1]!=0||response[2]!=0||response[3]!=1)throw new IOException();
    }
    public async Task<Reading> Measure(Target target,int round,string profile,ByeDpi? engine,CancellationToken cancel){
        if((engine==null)!=(profile=="baseline"))throw new InvalidOperationException();
        IPAddress? local=null;
        var at=DateTime.UtcNow;
        var clock=Stopwatch.StartNew();
        var stage=Failure.Dns;
        bool dns=false,timeout=false;
        bool? tcp=null,tls=null,verified=engine==null?null:false;
        int? status=null;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(8000);
        var t=limit.Token;
        try{
#if FLOW_TESTS
            string host="localhost";
            int port=new Uri(Lab.Base).Port;
#else
            string host=Host(target);
            int port=443;
#endif
            var ips=await Dns.GetHostAddressesAsync(host,AddressFamily.InterNetwork,t);
            if(ips.Length==0)throw new IOException();
            dns=true;
            lock(addresses){
                addresses.TryAdd(target,ips[0]);
                if(!ips.Contains(addresses[target]))stage=Failure.AddressChanged;
            }
            if(stage==Failure.AddressChanged)throw new IOException();
            IPAddress ip;lock(addresses)ip=addresses[target];
            var remote=new IPEndPoint(ip,port);
            int? pid=engine?.Pid;
            stage=engine==null?Failure.Tcp:Failure.Proxy;
            using var handler=new SocketsHttpHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false,
                ConnectCallback=async (_,token)=>{
                    var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);
                    try{
                        if(engine!=null&&!engine.Healthy())throw new IOException();
                        await socket.ConnectAsync(engine?.Endpoint.Address??remote,token);
                        var stream=new NetworkStream(socket,true);
                        if(engine!=null){
                            if(pid==null||ByeDpi.PeerPid((IPEndPoint)socket.RemoteEndPoint!, (IPEndPoint)socket.LocalEndPoint!)!=pid)
                                throw new IOException();
                            await Tunnel(stream,remote,token);
                            verified=true;
                        }else local=((IPEndPoint)socket.LocalEndPoint!).Address;
                        tcp=true;stage=Failure.Tls;
                        return stream;
                    }catch{socket.Dispose();throw;}
                },
                PlaintextStreamFilter=(ctx,_)=>{
                    tls=true;stage=Failure.Http;
                    if(pid.HasValue)local=ByeDpi.Outbound(pid.Value,remote);
                    return ValueTask.FromResult(ctx.PlaintextStream);
                }};
#if FLOW_TESTS
            handler.SslOptions.RemoteCertificateValidationCallback=Lab.Validate;
#endif
            using var client=new HttpClient(handler){Timeout=System.Threading.Timeout.InfiniteTimeSpan};
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FlowDPI/0.7.0");
            var url=new UriBuilder("https",host,port,target==Target.Discord?"/api/v10/gateway":"/").Uri;
            using var reply=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,t);
            status=(int)reply.StatusCode;
            stage=Classify(status.Value);
        }catch(Exception e) when(!cancel.IsCancellationRequested&&e is IOException or SocketException or HttpRequestException or OperationCanceledException){
            timeout=limit.IsCancellationRequested||e is OperationCanceledException;
            if(stage==Failure.Tcp)tcp=false;
            if(stage==Failure.Tls)tls=false;
        }
        cancel.ThrowIfCancellationRequested();
        if(engine!=null&&!engine.Healthy()){stage=Failure.RouteLost;verified=false;}
        return new(at,network,run,round,target,profile,dns,tcp,tls,status,timeout,stage,(int)clock.ElapsedMilliseconds,verified,0,TunnelStatus:context,Outbound:LinkCheck.PathFor(local));
    }
    public async Task<Reading[]> Round(int index,string profile,ByeDpi? engine,CancellationToken t,Target[]? targets=null){
        var batch=await Task.WhenAll((targets??Enum.GetValues<Target>()).Select(x=>Measure(x,index,profile,engine,t)));
        rows.AddRange(batch);
        return batch;
    }
    public void Commit(Memory mem,Origin source=Origin.Comparison){
        if(network==""||mem.Network()!=network)throw new EngineException(Fault.Conflict);
        foreach(var row in rows){
            var group=rows.Where(x=>x.Profile==row.Profile&&x.Destination==row.Destination&&(source!=Origin.Benchmark||x.Round>0)).ToArray();
            mem.Readings.Add(row with{Source=source,Confidence=source==Origin.Benchmark&&row.Round==0?0:Support(group.Length,group.Count(x=>x.Ok))});
        }
        Trim(mem);
    }
    public static void Trim(Memory mem){
        while(mem.Readings.Count>210){
            var expired=mem.Readings[0].Run;
            mem.Readings.RemoveAll(x=>x.Run==expired);
        }
    }
    public static byte[] Export(IEnumerable<Reading> data){
        var groups=data.GroupBy(x=>x.Run).Select((set,i)=>new{Run=i+1,Tests=set.Select(x=>new{
            x.Round,x.Source,x.Destination,x.Mode,x.Engine,x.Profile,x.Dns,x.Tcp,x.Tls,x.Http,x.Timeout,x.Error,x.Ms,x.TunnelStatus,x.Outbound,x.RouteVerified,x.Ok,x.Confidence,x.Acknowledged
        })});
        return JsonSerializer.SerializeToUtf8Bytes(new{Schema=2,DpiVerified=false,Runs=groups},
            new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}});
    }
}
