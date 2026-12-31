global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Net.Http;
global using System.Text.Json;
global using System.Security.Cryptography;
global using System.Runtime.InteropServices;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
namespace Flow;

enum Mode { Direct, Split, Reverse }
enum Phase { Off, Analyze, Test, Online, Recover, Limited, Error, Initializing, Stopping, Direct }
record Sample(bool Internet, bool Dns, bool Site, bool Gateway, bool Tube, bool Images, int? Ms, bool Outage = false, bool? Ws = null, bool? TubeDns = null, bool? CdnDns = null, bool? OEmbed = null,bool TimedOut=false)
{
    public bool Discord => Dns && Site && Gateway && Ws == true;
    public bool Youtube => Tube && Images && OEmbed!=false && TubeDns == true && CdnDns == true;
    public bool DnsFailed => !Dns || TubeDns == false || CdnDns == false;
    public bool Good => Internet && Discord && Youtube;
    public int Mask => (Discord ? 0 : 1) | (Youtube ? 0 : 2);
    public bool Partial => Internet && Mask is 1 or 2;
    public string? YoutubeFailure {get;init;}
}
static class HealthTiming
{
    internal static string? FilePath;
    static readonly object gate=new();
    public static void Record(string operation,long start,string result=""){
        if(FilePath is not {} path)return;
        var line=$"{DateTime.UtcNow:O} {operation} {Environment.TickCount64-start}ms {result}\n";
        _=Task.Run(()=>{
            lock(gate)try{
                if(File.Exists(path)&&new FileInfo(path).Length>131072)File.Move(path,path+".old",true);
                File.AppendAllText(path,line);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        });
    }
}
class Probes
{
#if FLOW_TESTS
    static HttpClient client=>Lab.Client;
#else
    static readonly HttpClient client = new(new SocketsHttpHandler { UseProxy=false, AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.Zero }) { MaxResponseContentBufferSize = 65536, Timeout = TimeSpan.FromSeconds(7) };
#endif
#if !FLOW_TESTS
    static Probes() => client.DefaultRequestHeaders.UserAgent.ParseAdd("FlowDPI/1.0.0");
#endif
    static async Task<int?> Check(string url, CancellationToken token,HttpClient http,Action timeout,Action<string> failure)
    {
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(7000);
            var clock = Stopwatch.StartNew();
#if FLOW_TESTS
            string address=Lab.Base+"/"+url;
#else
            string address = "https://" + url;
#endif
            using var r = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!r.IsSuccessStatusCode){failure("HTTP "+(int)r.StatusCode);return null;}
            if (url.Contains("gateway"))
            {
                await r.Content.LoadIntoBufferAsync(8192, deadline.Token);
                using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(deadline.Token));
                if (j.RootElement.GetProperty("url").GetString()?.StartsWith("wss://") != true) return null;
            }
            if(url.Contains("oembed")){
                await r.Content.LoadIntoBufferAsync(16384,deadline.Token);
                using var data=JsonDocument.Parse(await r.Content.ReadAsStringAsync(deadline.Token));
                if(data.RootElement.GetProperty("type").GetString()!="video")return null;
            }
            if (url.Contains("ytimg"))
            {
                if (r.Content.Headers.ContentType?.MediaType != "image/jpeg") return null;
                using var body = await r.Content.ReadAsStreamAsync(deadline.Token);
                byte[] head = new byte[3];
                await body.ReadExactlyAsync(head, deadline.Token);
                if (head[0] != 255 || head[1] != 216 || head[2] != 255) return null;
            }
            return (int)clock.ElapsedMilliseconds;
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested){timeout();failure("timeout");return null;}
        catch(HttpRequestException e) when(!token.IsCancellationRequested){failure(e.HttpRequestError.ToString());return null;}
        catch (Exception e) when (!token.IsCancellationRequested) {failure(e.GetType().Name);return null;}
    }
    public static async Task<bool> Hello(CancellationToken token,IWebProxy? route=null,Action? timeout=null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(6500);
        using var socket = new System.Net.WebSockets.ClientWebSocket();
        try
        {
#if FLOW_TESTS
            socket.Options.Proxy=route;
            socket.Options.RemoteCertificateValidationCallback=Lab.Validate;
            await socket.ConnectAsync(new Uri(Lab.Base.Replace("https://","wss://")+"/ws"),limit.Token);
#else
            socket.Options.Proxy=route;
            await socket.ConnectAsync(new Uri("wss://gateway.discord.gg/?v=10&encoding=json"), limit.Token);
#endif
            var buffer = new byte[4096];
            int length = 0;
            while (length < buffer.Length)
            {
                var r = await socket.ReceiveAsync(buffer.AsMemory(length), limit.Token);
                if (r.MessageType != System.Net.WebSockets.WebSocketMessageType.Text) return false;
                length += r.Count;
                if (r.EndOfMessage)
                {
                    using var j = JsonDocument.Parse(buffer.AsMemory(0, length));
                    bool hello = j.RootElement.GetProperty("op").GetInt32() == 10;
                    await socket.CloseOutputAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "", limit.Token);
                    return hello;
                }
            }
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested){timeout?.Invoke();}
        catch (Exception) when (!token.IsCancellationRequested) { }
        token.ThrowIfCancellationRequested();
        return false;
    }
    public static Task<Sample> Run(CancellationToken token)=>Task.Run(()=>Collect(client,null,token),token);
    public static async Task<bool> Media(IWebProxy? route,CancellationToken cancel){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(8000);
        using var handler=new SocketsHttpHandler{UseProxy=route!=null,Proxy=route,UseCookies=false,AllowAutoRedirect=false};
#if FLOW_TESTS
        handler.SslOptions.RemoteCertificateValidationCallback=Lab.Validate;
        var url=Lab.Base+"/media";
#else
        var url="https://developer.mozilla.org/shared-assets/videos/flower.mp4";
#endif
        using var http=new HttpClient(handler);
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.Range=new System.Net.Http.Headers.RangeHeaderValue(0,32767);
        try{
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,limit.Token);
            if(response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.PartialContent)||
               response.Content.Headers.ContentType?.MediaType!="video/mp4")return false;
            using var stream=await response.Content.ReadAsStreamAsync(limit.Token);
            byte[] data=new byte[32768];
            await stream.ReadExactlyAsync(data,limit.Token);
            return data.AsSpan(4,4).SequenceEqual("ftyp"u8);
        }catch(Exception e) when(!cancel.IsCancellationRequested&&e is HttpRequestException or OperationCanceledException or IOException){return false;}
    }
    public static async Task<int?> Cdn(IWebProxy? route,CancellationToken cancel){
        using var handler=new SocketsHttpHandler{UseProxy=route!=null,Proxy=route,UseCookies=false,AllowAutoRedirect=false};
#if FLOW_TESTS
        handler.SslOptions.RemoteCertificateValidationCallback=Lab.Validate;
        var url=Lab.Base+"/cdn";
#else
        var url="https://redirector.googlevideo.com/";
#endif
        using var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(6)};
        using var request=new HttpRequestMessage(HttpMethod.Head,url);
        try{
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel);
            return (int)response.StatusCode;
        }catch(Exception e) when(!cancel.IsCancellationRequested&&e is HttpRequestException or OperationCanceledException){return null;}
    }
    public static async Task<Sample> Routed(IWebProxy proxy,CancellationToken t){
        using var handler=new SocketsHttpHandler{Proxy=proxy,UseProxy=true,UseCookies=false,AllowAutoRedirect=false,PooledConnectionLifetime=TimeSpan.Zero};
#if FLOW_TESTS
        handler.SslOptions.RemoteCertificateValidationCallback=Lab.Validate;
#endif
        using var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=65536};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("FlowDPI/1.0.0");
        return await Collect(http,proxy,t);
    }
    static async Task<Sample> Collect(HttpClient http,IWebProxy? proxy,CancellationToken token)
    {
        async Task<T> Timed<T>(string label,Task<T> task){
            long start=Environment.TickCount64;
            try{var value=await task.ConfigureAwait(false);HealthTiming.Record(label,start,value?.ToString()??"failed");return value;}
            catch{HealthTiming.Record(label,start,"cancelled");throw;}
        }
        var resolving=Task.WhenAll(new[] { "discord.com", "www.youtube.com", "i.ytimg.com" }.Select(host => Timed("dns."+host,Transport.Resolve(
#if FLOW_TESTS
            "localhost",
#else
            host,
#endif
            token))));
        int timedOut=0;
        void Deadline()=>Interlocked.Exchange(ref timedOut,1);
        var greeting=Timed("discord.ws",Hello(token,proxy,Deadline));
        string[] labels=["control","discord.web","discord.api","youtube.web","youtube.image","youtube.oembed"];
        var errors=new string?[labels.Length];
        async Task<int?> Request(string url,int i){
            long start=Environment.TickCount64;
            try{
                var ms=await Check(url,token,http,Deadline,reason=>errors[i]=reason).ConfigureAwait(false);
                if(ms==null)errors[i]??="invalid";
                return ms;
            }finally{HealthTiming.Record(labels[i],start,errors[i]??(token.IsCancellationRequested?"cancelled":"ok"));}
        }
        var requests=Task.WhenAll(new[] { "www.microsoft.com/", "discord.com/", "discord.com/api/v10/gateway", "www.youtube.com/", "i.ytimg.com/vi/M7lc1UVf-VE/default.jpg","www.youtube.com/oembed?url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3DM7lc1UVf-VE&format=json" }.Select(Request));
        await Task.WhenAll(resolving,greeting,requests).ConfigureAwait(false);
        var dns=await resolving;var hello=await greeting;var v=await requests;
        bool outage = false;
        if (!hello || v[1] == null || v[2] == null) try
            {
#if FLOW_TESTS
                string status=Lab.Base+"/status";
#else
                string status = "https://discordstatus.com/api/v2/status.json";
#endif
                using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
                budget.CancelAfter(1500);
                using var j = JsonDocument.Parse(await http.GetStringAsync(status, budget.Token));
                outage = j.RootElement.GetProperty("status").GetProperty("indicator").GetString() is "major" or "critical";
            }
            catch (Exception) when (!token.IsCancellationRequested) { }
        token.ThrowIfCancellationRequested();
        var times = v.Skip(1).OfType<int>().Order().ToArray();
        string? failure=!dns[1]?"DNS youtube":!dns[2]?"DNS ytimg":errors[3]!=null?"Web · "+errors[3]:
            errors[4]!=null?"ytimg · "+errors[4]:errors[5]!=null?"oEmbed · "+errors[5]:null;
        return new(v[0] != null || times.Length > 0 || hello, dns[0], v[1] != null, v[2] != null, v[3] != null, v[4] != null, times.Length == 0 ? null : times[(times.Length - 1) / 2], outage, hello, dns[1], dns[2],v[5]!=null,timedOut!=0){YoutubeFailure=failure};
    }
}
enum Outcome { Unpaired, Inconclusive, AlreadyDirect, Improved, Failed }
enum TunnelState { Unknown, Detected, NotDetected }
enum SocketPath { Unknown, Tunnel, Other, Loopback }
static class LinkCheck
{
    internal static bool Tunnel(NetworkInterfaceType type,string description) =>
        type is NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp ||
        new[]{"Wintun","WireGuard","VPN","TAP-Windows","TUN Adapter","Tailscale"}.Any(s=>description.Contains(s,StringComparison.OrdinalIgnoreCase));
    static NetworkInterface[] Active()=>NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();
    public static TunnelState State(){
        try{
            var links=Active();
            if(links.Length==0)return TunnelState.Unknown;
            return links.Any(n=>Tunnel(n.NetworkInterfaceType,n.Description))?TunnelState.Detected:TunnelState.NotDetected;
        }catch(NetworkInformationException){return TunnelState.Unknown;}
    }
    public static SocketPath PathFor(IPAddress? local){
        if(local==null)return SocketPath.Unknown;
        if(IPAddress.IsLoopback(local))return SocketPath.Loopback;
        try{
            var matches=Active().Where(n=>n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.Equals(local))).ToArray();
            if(matches.Length==1)return Tunnel(matches[0].NetworkInterfaceType,matches[0].Description)?SocketPath.Tunnel:SocketPath.Other;
        }catch(NetworkInformationException){}
        return SocketPath.Unknown;
    }
}
record Observation(string Id, Mode Strategy, int Mask, bool Ok, int? Ms, bool Recovery, DateTime At, string? Adapter = null, string? Profile = null,bool Trial=false,int? DurationMs=null,
    Outcome Result=Outcome.Unpaired,int? BaselineMs=null,bool TimedOut=false,int? CpuMs=null,int? WorkingKiB=null,RepairCause Reason=RepairCause.None,bool Paired=false,Guid? Session=null,BenchSet Scope=BenchSet.All,Fault StartFault=Fault.None,int? Affected=null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Plan Key => Adapter != null && Profile != null ? new(Adapter, Profile, Mask) :
        Strategy == Mode.Direct ? Plan.Direct : new("legacy", Strategy.ToString(), Mask);
}
record Evidence(double Score, int Samples, int Successes, double Weight,int Gains=0,int Timeouts=0,int Changes=0);
class Memory
{
    public string Salt { get; set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public List<Observation> Log { get; set; } = [];
    public string Language { get; set; } = "auto";
    public int Theme { get; set; } = 2;
    public int Motion { get; set; } = 2;
    public BenchSet Scope{get;set;}
    public List<Reading> Readings{get;set;}=[];
    public List<ClientProfile> Clients{get;set;}=[];
    public bool UseProxy{get;set;}
    public bool Smart{get;set;}
    public bool PreferDirect{get;set;}
    public BrowserId? PowerBrowser{get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public BrowserId? LaunchTarget=>UseProxy&&!Smart&&PowerBrowser is {} id&&Enum.IsDefined(id)&&
        Applications.Mode(this,id)==RoutingMode.Enabled?id:null;
    public string ProxyHost{get;set;}="127.0.0.1";
    public int ProxyPort{get;set;}=1080;
    public bool Tray { get; set; }
    public bool Opaque { get; set; }
    public bool Still { get; set; }
    // Local Windows route lookups only. No sockets or external probes.
    [DllImport("iphlpapi.dll")]
    static extern uint GetBestInterfaceEx(byte[] destination,out uint index);
    static string Route(string address){
        var target=new IPEndPoint(IPAddress.Parse(address),0).Serialize();
        return GetBestInterfaceEx(target.Buffer.ToArray(),out var index)==0?index.ToString():"-";
    }

    public string Network()
    {
        var links = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n=>{
                var ip=n.GetIPProperties();
                var dns=string.Join(",",ip.DnsAddresses.Select(a=>a.ToString()));
                return ip.GatewayAddresses.Select(g=>n.Id+"|"+g.Address+"|"+dns);
            }).Order();
        string key = string.Join(",", links);
        // Include Windows network names only inside the salted digest so two WLANs using the same router IP can differ.
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var type = Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))!;
                dynamic manager = Activator.CreateInstance(type)!;
                var ids = new List<string>();
                foreach (dynamic profile in manager.GetNetworks(1)) ids.Add((string)profile.GetName());
                if (ids.Count > 0) key += "|" + string.Join(",", ids.Order());
            }
            catch (Exception e) when (e is COMException or ArgumentException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException) { }
        }
        if (key == "") return "";
        if(OperatingSystem.IsWindows())key+="|"+Route("1.1.1.1")+"|"+Route("208.67.222.222")+"|"+Route("2606:4700:4700::1111");
        return Convert.ToHexString(HMACSHA256.HashData(Convert.FromHexString(Salt), Encoding.UTF8.GetBytes(key+"|"+LinkCheck.State())))[..16];
    }
    public Evidence History(string id, Plan key)
    {
        var a = Log.Where(x => x.Id == id && x.Key == key).TakeLast(24).Reverse().ToArray();
        double success = (a.Count(x => x.Ok) + 2d) / (4 + a.Length);
        int changes = a.Zip(a.Skip(1)).Count(p => p.First.Ok != p.Second.Ok);
        if(key.Adapter==ByeDpi.Id)return Benchmark.History(this,id,key,a);
        var score = 100 * success - 12d * changes / Math.Max(1, a.Length) - a.Take(4).Count(x => !x.Ok) * 6
            - a.Count(x => x.Recovery) * 5d / Math.Max(1, a.Length) - Math.Min(3, a.Where(x => x.Ok && x.Ms.HasValue).Select(x => x.Ms!.Value).DefaultIfEmpty(750).Average() / 500)
            + (a.FirstOrDefault()?.Ok == true ? 5 : 0);
        return new(score, a.Length, a.Count(x => x.Ok), a.Length / (4d + a.Length));
    }
}
class Store(string file)
{
    const string Lib = "winsqlite3.dll";
    byte[]? savedHash;
    DateTime savedAt;
    [DllImport(Lib)] static extern int sqlite3_open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out nint db);
    [DllImport(Lib)] static extern int sqlite3_close(nint db);
    delegate int Callback(nint ctx, int count, nint vals, nint names);
    [DllImport(Lib)] static extern int sqlite3_exec(nint db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, Callback cb, nint ctx, nint err);
    string? Exec(string sql)
    {
        if (sqlite3_open(file, out var db) != 0) { sqlite3_close(db); throw new IOException(); }
        string? value = null;
        try
        {
            if (sqlite3_exec(db, "PRAGMA trusted_schema=OFF; PRAGMA secure_delete=ON; CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY,data TEXT);" + sql,
                (_, _, p, _) => { value = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(p)); return 0; }, 0, 0) != 0) throw new IOException();
            return value;
        }
        finally { sqlite3_close(db); }
    }
    public Memory Load()
    {
        var s = Exec("SELECT CASE WHEN length(data)<=524288 THEN data ELSE 'invalid' END FROM state WHERE id=1");
        if (s == null || s == "1") return new(){Smart=true};
        var bytes=Convert.FromBase64String(s);
        var m = JsonSerializer.Deserialize<Memory>(bytes) ?? throw new InvalidDataException();
        if (m.PowerBrowser is {} app&&!Enum.IsDefined(app)||!Enum.IsDefined(m.Scope)||m.Readings==null||m.Readings.Count>210||m.Readings.Any(x=>x==null||!x.Valid())||!Applications.Valid(m.Clients)||!new ProxyEndpoint(m.ProxyHost,m.ProxyPort).Valid || m.Language is not ("ru" or "en" or "auto") || m.Theme is < 0 or > 2 || m.Log == null || m.Log.Count > 400 || m.Log.Any(x => x == null || (x.Adapter == null) != (x.Profile == null) || (x.Adapter != null && (!Plan.ValidKey(x.Adapter) || !Plan.ValidKey(x.Profile) || (x.Adapter == "direct" ? x.Key != Plan.Direct : x.Mask == 0))) || !Enum.IsDefined(x.Strategy) || x.Id?.Length != 16 || x.Id.Any(c => !Uri.IsHexDigit(c)) || x.Mask is < 0 or > 3 || x.Affected is <0 or >3 || !Enum.IsDefined(x.Scope)||!Enum.IsDefined(x.StartFault)||!Enum.IsDefined(x.Reason)||!Enum.IsDefined(x.Result)||x.BaselineMs is <0 or >120000||x.CpuMs is <0 or >10000000||x.WorkingKiB is <0 or >100000000||x.DurationMs is <0 or >180000 || x.Ms is < 0 or > 120000) || Convert.FromHexString(m.Salt).Length != 32) throw new InvalidDataException();
        savedHash=SHA256.HashData(bytes);savedAt=File.GetLastWriteTimeUtc(file);
        return m;
    }
    public void Save(Memory m){
        var bytes=JsonSerializer.SerializeToUtf8Bytes(m);
        if(bytes.Length>393216)throw new InvalidDataException();
        var hash=SHA256.HashData(bytes);
        if(savedHash!=null&&hash.AsSpan().SequenceEqual(savedHash)&&File.Exists(file)&&File.GetLastWriteTimeUtc(file)==savedAt)return;
        Exec("REPLACE INTO state VALUES(1,'" + Convert.ToBase64String(bytes) + "')");
        savedHash=hash;savedAt=File.GetLastWriteTimeUtc(file);
    }
}
partial class Core(Memory mem, IEnumerable<IEngine> engines, Func<CancellationToken, Task<Sample>> probe, Action save, Action<Phase, string> report)
{
    readonly Adapters session = new(engines);
    public Core(Memory m, IEngine engine, Func<CancellationToken, Task<Sample>> read, Action persist, Action<Phase, string> status)
        : this(m, new[] { engine }, read, persist, status) { }
    public string Id = "";
    public Stage Stage => session.Stage;
    public bool Alive => session.Active;
    public Plan Current => session.Current;
    public IEnumerable<(Capabilities Info, AdapterReport Report)> Reports => session.Reports;
    public Phase Verified => Stage == Stage.CleanupFailed ? Phase.Error : VerifiedBrowser!=null&&Alive ? Phase.Online : Last?.Good != true || lastPath != Current ? Phase.Limited :
        Current == Plan.Direct && Stage == Stage.Idle ? Phase.Direct : Alive ? Phase.Online : Phase.Error;
    public Plan? Snapshot { get; private set; }
    string snapshotNetwork = "";
    public Sample? Last;
    int busy;
    public async Task Stop()
    {
        if (Interlocked.Exchange(ref busy, 1) != 0) throw new InvalidOperationException("busy");
        try { VerifiedBrowser=null;await session.Stop(); Snapshot = null; if (Last?.Good == true && lastPath != Plan.Direct) Last = null; }
        finally { Volatile.Write(ref busy, 0); }
    }
    Plan lastPath = Plan.Direct;
    async Task<Sample> Read(CancellationToken t)
    {
        if(stableNetwork!=null)await Task.Run(CheckNetwork,t).WaitAsync(t);
        var result = await session.Measure(probe, t).WaitAsync(t);
        if(stableNetwork!=null)await Task.Run(CheckNetwork,t).WaitAsync(t);
        t.ThrowIfCancellationRequested();
        lastPath = Current;
        return Last = result;
    }
    public async Task<bool> Monitor(CancellationToken t)
    {
        if (Interlocked.Exchange(ref busy, 1) != 0) throw new InvalidOperationException("busy");
        try { return (await Read(t)).Good && (Current == Plan.Direct || Alive); }
        finally { Volatile.Write(ref busy, 0); }
    }
    void Record(Plan p, bool ok, bool recovery)
    {
        if (Id == "" || Last == null) return;
        Append(p,ok,Last.Ms,recovery,timedOut:Last.TimedOut);
    }
    public async Task<bool> Cycle(bool recovery, CancellationToken t)
    {
        if (Interlocked.Exchange(ref busy, 1) != 0) throw new InvalidOperationException("busy");
        try { return await Evaluate(recovery, t); }
        catch { await session.Stop(); throw; }
        finally { Volatile.Write(ref busy, 0); }
    }
    // Explicit mode never falls through to a direct web request on failure.
    public async Task<bool> Explicit(string adapter,CancellationToken t){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        try{
            t.ThrowIfCancellationRequested();
            bool opening=Current==Plan.Direct;
            if(opening){
                var selected=Preferred(adapter);
                if(selected==null){
                    var reason=Reports.FirstOrDefault(x=>x.Info.Id==adapter).Report?.Availability;
                    throw new EngineException(reason is null or Fault.None?Fault.Unsupported:reason.Value);
                }
                await session.Start(selected,t,()=>report(Phase.Initializing,adapter));
                report(Phase.Test,"proxy");
            }else if(Current.Adapter!=adapter)throw new EngineException(Fault.Conflict);
            bool first=(await Read(t)).Good;
            if(!opening&&Alive&&first){Record(Current,true,false);return true;}
            if(!first)report(Phase.Recover,"proxy");
            bool second=(await Read(t)).Good;
            bool ok=second&&(first||(await Read(t)).Good)&&(Alive||session.Confirm());
            Record(Current,ok,false);
            if(ok){Snapshot=Current;snapshotNetwork=Id;}
            return ok;
        }catch{await session.Stop();throw;}
        finally{Volatile.Write(ref busy,0);}
    }
    static bool Suppress(Sample s) => !s.Internet || s.Outage || s.DnsFailed;
    async Task<bool> TryPlan(Plan p, bool recovery, CancellationToken t)
    {
        await session.Start(p, t, () => report(Phase.Initializing, p.Adapter));
        report(Phase.Test, p.Adapter + " · " + p.Profile);
        bool ok = (await Read(t)).Good && (await Read(t)).Good && session.Confirm();
        Record(p, ok, recovery);
        if (ok) { Snapshot = p; snapshotNetwork = Id; return true; }
        await session.Stop();
        return false;
    }
    async Task<bool> Evaluate(bool recovery, CancellationToken t)
    {
        var previous = Current;
        bool rollback = previous != Plan.Direct && Snapshot == previous && snapshotNetwork == Id;
        report(recovery ? Phase.Recover : Phase.Analyze, "");
        for (int i = 0; i < 2; i++)
        {
            var reading = await Read(t);
            if (reading.Good && (previous == Plan.Direct || Alive))
            {
                Record(previous, true, recovery);
                return true;
            }
            if (!recovery && !reading.Internet) break;
        }
        if (Suppress(Last!)) return false;
        Record(previous, false, recovery);
        await session.Stop();
        if (previous != Plan.Direct)
        {
            if ((await Read(t)).Good) { Record(Plan.Direct, true, true); return true; }
            if (Suppress(Last!)) return false;
        }
        int target = Last!.Mask;
        var choices = session.Candidates(target).Where(p => p != previous)
            .OrderByDescending(p => mem.History(Id, p).Score).Take(3).ToArray();
        EngineException? rejected = null;
        bool measured = false;
        foreach (var plan in choices)
        {
            t.ThrowIfCancellationRequested();

            try {
                if (await TryPlan(plan, recovery, t)) return true;
                measured = true;
            }
            catch (EngineException e) when (e.Kind is Fault.Arguments or Fault.Exited)
            {
                await session.Stop();
                if (rollback) break;
                rejected = e;
                continue;
            }
            if (Suppress(Last!)) break;
        }
        if (rollback && !Suppress(Last!))
        {
            report(Phase.Recover, previous.Adapter + " · " + previous.Profile);
            if (await TryPlan(previous, true, t)) return true;
        }
        if (!measured && !rollback && rejected != null) throw rejected;
        if (choices.Length == 0 && !rollback) return false;
        return (await Read(t)).Good;
    }
}
