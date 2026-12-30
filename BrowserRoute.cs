using System.Net;
using System.Net.Sockets;
using System.Text;
namespace Flow;

enum RouteProof { Off, Checking, Proxied, Direct, Unknown, Unavailable }
enum Playback { Untested, Playing, Sustained, Error, Stalled }

sealed class BrowserRoute:IDisposable
{
    public BrowserRoute(BrowserId id=BrowserId.Edge){Id=id;Executable=Applications.PathFor(id);}
    public BrowserId Id{get;}
    public string Executable{get;}
    public bool Installed=>File.Exists(Executable);
    public DateTime? LastAt{get;private set;}
    public RouteProof LastProof{get;private set;}
    public long? LastMs{get;private set;}
    public string? LastProxy{get;private set;}
    public bool Compatible(){
        try{
            if(Applications.Identify(Executable)!=Id||File.GetAttributes(Executable).HasFlag(FileAttributes.ReparsePoint))return false;
            using var file=File.OpenRead(Executable);
            if(!Trusted(Executable))return false;
            // The input is a signed PE image. X509CertificateLoader accepts certificate files only.
#pragma warning disable SYSLIB0057
            using var signer=System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(Executable);
#pragma warning restore SYSLIB0057
            return signer.Subject.StartsWith(Id==BrowserId.Edge?"CN=Microsoft Corporation,":"CN=Google LLC,",StringComparison.Ordinal);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or CryptographicException){return false;}
    }
    public RouteProof Proof{get;private set;}
    public string? PlayerError{get;private set;}
    public bool Buffered{get;private set;}
    public Playback Video{get;private set;}
    public event Action? Changed;
    nint job;
    Process? browser;
    CancellationTokenSource? lifetime;
    public bool Launched=>browser!=null;
    public bool Reachable{get;private set;}
    public int OwnedRequests{get;private set;}
    public bool Acknowledged{get;private set;}
    public Reading? Remote{get;private set;}
    public bool ServicesPassed=>ServiceMask==15;
    internal int? ServiceMask{get;private set;}
    internal static int? ParseServices(string suffix)=>suffix.Length==5&&suffix.StartsWith("mask",StringComparison.Ordinal)
        &&int.TryParse(suffix.AsSpan(4),System.Globalization.NumberStyles.AllowHexSpecifier,null,out var mask)?mask:null;
    public bool Running=>lifetime!=null;

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileNative { public uint size; public string path; public nint handle,subject; }
    [StructLayout(LayoutKind.Sequential)]
    struct Trust { public uint size; public nint policy,client; public uint ui,revocation,choice; public nint file; public uint action; public nint state,url; public uint flags,context; public nint settings; }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(nint window,ref Guid action,ref Trust data);
    internal static bool Trusted(string path){
        var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var info=new FileNative{size=(uint)Marshal.SizeOf<FileNative>(),path=path};
        var data=new Trust{size=(uint)Marshal.SizeOf<Trust>(),ui=2,choice=1,flags=0x1000,file=Marshal.AllocHGlobal((int)info.size)};
        Marshal.StructureToPtr(info,data.file,false);
        try{return WinVerifyTrust(-1,ref action,ref data)==0;}
        finally{Marshal.DestroyStructure<FileNative>(data.file);Marshal.FreeHGlobal(data.file);}
    }
    public void Dispose(){
        lifetime?.Cancel();
        if(job!=0){ByeDpi.CloseHandle(job);job=0;}
        browser?.Dispose();browser=null;lifetime=null;
    }
    public async Task Run(ByeDpi proxy,bool ru,CancellationToken cancel,bool checkOnly=false,string network="",string plan="standard",bool services=false,bool baseline=false,Flowseal? trial=null
#if FLOW_TESTS
        ,bool direct=false,bool playback=false
#endif
    ){
        ServiceMask=null;
        if(services&&!checkOnly||baseline&&!services)throw new ArgumentException();
        if(trial!=null&&(services||baseline||checkOnly))throw new ArgumentException();
        if(Running || (trial!=null ? !trial.Healthy()||proxy.Healthy() : !proxy.Healthy()))throw new EngineException(Fault.Conflict);
        using var session=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        lifetime=session;
        var clock=Stopwatch.StartNew();
        var endpoint=proxy.Endpoint.ToString();
        void Capture(){
            LastAt=DateTime.UtcNow;LastMs=clock.ElapsedMilliseconds;LastProxy=endpoint;LastProof=Proof;
        }
        Remote=null;Acknowledged=false;OwnedRequests=0;Reachable=false;
        PlayerError=null;Buffered=false;Video=Playback.Untested;Proof=RouteProof.Checking;
        bool captured=false;
        string? profile=null;
        try{
            if(!Installed){Proof=RouteProof.Unavailable;return;}
            using var file=File.OpenRead(Executable);
            if(!Compatible()){Proof=RouteProof.Unavailable;return;}
            var pid=trial==null?proxy.Pid!.Value:-1;
            using var listener=new TcpListener(IPAddress.Loopback,0);
            listener.ExclusiveAddressUse=true;listener.Start(4);
            var key="/"+Convert.ToHexString(RandomNumberGenerator.GetBytes(18))+"/";
            var origin="http://"+listener.LocalEndpoint;
            var options=new ProcessStartInfo(Executable){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Executable)!};
            profile=Directory.CreateTempSubdirectory("FlowDPI-Browser-").FullName;
            foreach(string arg in new[]{"--user-data-dir="+profile,Id==BrowserId.Edge?"--inprivate":"--incognito","--no-first-run","--no-default-browser-check","--disable-background-networking","--disable-sync","--disable-quic","--proxy-server=socks5://"+proxy.Endpoint})options.ArgumentList.Add(arg);
#if FLOW_TESTS
            if(direct&&playback){
                options.ArgumentList.Remove("--proxy-server=socks5://"+proxy.Endpoint);
                options.ArgumentList.Add("--no-proxy-server");
            }
            options.ArgumentList.Add("--headless=new");options.CreateNoWindow=true;
#else
            if(checkOnly){options.ArgumentList.Add("--headless=new");options.CreateNoWindow=true;}
#endif
#if FLOW_TESTS
            if(!direct)
#endif
            if(trial!=null){
                options.ArgumentList.Remove("--proxy-server=socks5://"+proxy.Endpoint);
                options.ArgumentList.Remove("--disable-quic");
                options.ArgumentList.Add("--no-proxy-server");
            }else if(baseline){
                options.ArgumentList.Remove("--proxy-server=socks5://"+proxy.Endpoint);
                options.ArgumentList.Add("--no-proxy-server");
            }else options.ArgumentList.Add("--proxy-bypass-list=<-loopback>");
            options.ArgumentList.Add(origin+key);
            session.Token.ThrowIfCancellationRequested();
            job=ByeDpi.NewJob();
            browser=Process.Start(options)??throw new IOException();
            if(!ByeDpi.AssignProcessToJobObject(job,browser.Handle)){
                if(!browser.HasExited)browser.Kill(true);
                throw new IOException();
            }
            Changed?.Invoke();
            if(trial==null)using(var greeting=CancellationTokenSource.CreateLinkedTokenSource(session.Token)){
                greeting.CancelAfter(2000);
                await ByeDpi.Greet(proxy.Endpoint,greeting.Token);
            }
            Reachable=true;Changed?.Invoke();
            var exit=browser.WaitForExitAsync(session.Token);
            using var initial=CancellationTokenSource.CreateLinkedTokenSource(session.Token);
            initial.CancelAfter(services?27000:20000);
            while(!exit.IsCompleted){
                var token=checkOnly||Proof==RouteProof.Checking?initial.Token:session.Token;
                var accept=listener.AcceptTcpClientAsync(token).AsTask();
                if(await Task.WhenAny(exit,accept)==exit){session.Cancel();break;}
                using var peer=await accept;
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
                limit.CancelAfter(11000);
                try{
                    var stream=peer.GetStream();
                    string path=await ReadPath(stream,limit.Token);
                    if(!path.StartsWith(key,StringComparison.Ordinal))continue;
                    int? owner=ByeDpi.PeerPid((IPEndPoint)peer.Client.RemoteEndPoint!, (IPEndPoint)peer.Client.LocalEndPoint!);
                    if(owner==null||(trial==null ? !proxy.Healthy()||proxy.Pid!=pid : !trial.Healthy())){
                        Proof=RouteProof.Unknown;return;
                    }
                    Proof=owner==pid?RouteProof.Proxied:RouteProof.Direct;
                    if(owner==pid)OwnedRequests++;
                    if(owner!=pid||path==key&&!captured){Capture();captured=true;}
#if FLOW_TESTS
                    if(playback&&direct){if(owner==pid)throw new IOException();}
                    else
#endif
                    if(trial==null&&(baseline?owner==pid:owner!=pid))return;
                    string suffix=path[key.Length..];
                    if(suffix=="buffered")Buffered=true;
                    if(suffix=="playing")Video=Playback.Playing;
                    if(suffix=="stable"&&Buffered&&Video==Playback.Playing&&clock.Elapsed>=TimeSpan.FromSeconds(60))Video=Playback.Sustained;
                    if(suffix=="stalled"&&Video!=Playback.Sustained)Video=Playback.Stalled;
                    if(suffix is "error" or "error2" or "error5" or "error100" or "error101" or "error150" or "error153" or "errorScript"){
                        PlayerError=suffix[5..];Video=Playback.Error;
                    }
                    Changed?.Invoke();
                    if(services&&suffix!=""){
                        if(captured&&(baseline||OwnedRequests>=2))ServiceMask=ParseServices(suffix);
                        Capture();
                        return;
                    }
                    if(checkOnly&&!services){
                        if(suffix=="received"&&Remote!=null){
                            Acknowledged=true;Capture();return;
                        }
                        if(suffix!=""||Remote!=null)continue;
                        var test=new Validation(network);
                        var reading=await test.Measure(Target.Discord,0,plan,proxy,token);
                        Remote=reading with{Confidence=0.2,Source=Id==BrowserId.Edge?Origin.Edge:Origin.Chrome};
                        if(!proxy.Healthy()||proxy.Pid!=pid){Proof=RouteProof.Unknown;return;}
                    }
                    string html=suffix==""?Page(ru,trial!=null).Replace("FlowDPI · Edge","FlowDPI · "+Id):"";
                    if(services)html=ServicePage;
                    else if(checkOnly)html="<meta charset=utf-8><title>FlowDPI</title><p>"+(Remote?.Http?.ToString()??"No HTTP")+"</p><script>fetch('received',{credentials:'omit'})</script>";
#if FLOW_TESTS
                    if(playback&&suffix=="")html=html.Replace("onError:","onReady:e=>{e.target.mute();e.target.playVideo()},onError:").Replace("</script>","start(document.querySelector('button'))</script>");
#endif
                    var bytes=Encoding.UTF8.GetBytes(html);
                    await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: origin\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n"),limit.Token);
                    await stream.WriteAsync(bytes,limit.Token);
                }catch(OperationCanceledException) when(!token.IsCancellationRequested){}
                catch(IOException){}
            }
            Proof=Proof==RouteProof.Checking?RouteProof.Unknown:RouteProof.Off;
        }catch(OperationCanceledException){Proof=session.IsCancellationRequested?RouteProof.Off:RouteProof.Unknown;}
        catch(Exception){Proof=RouteProof.Unknown;}
        finally{
            if(Proof is RouteProof.Unknown or RouteProof.Unavailable)Capture();
            if(Proof==RouteProof.Proxied)Proof=RouteProof.Off;
            Dispose();Changed?.Invoke();
            if(profile!=null)await Task.Run(()=>CleanProfile(profile));
        }
    }
    // Only the fresh directory returned to this session, never an existing Edge profile.
    static void CleanProfile(string profile){
        var dir=new DirectoryInfo(profile);
        if(dir.Parent?.FullName.TrimEnd('\\')!=Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')||
           !dir.Name.StartsWith("FlowDPI-Browser-",StringComparison.Ordinal))return;
        for(int i=0;i<4;i++){
            try{
                dir.Refresh();
                if(!dir.Exists||dir.Attributes.HasFlag(FileAttributes.ReparsePoint))return;
                dir.Delete(true);return;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){Thread.Sleep(120);}
        }
    }
    static async Task<string> ReadPath(NetworkStream stream,CancellationToken token){
        byte[] buffer=new byte[8192];
        for(int used=0;used<buffer.Length;){
            int n=await stream.ReadAsync(buffer.AsMemory(used),token);
            if(n==0)break;
            used+=n;
            var headers=Encoding.ASCII.GetString(buffer,0,used);
            if(headers.Contains("\r\n\r\n"))return headers.Split("\r\n")[0].Split(' ') is ["GET",var path,"HTTP/1.1"]?path:"";
        }
        return "";
    }
    // Independent anonymous checks from the browser's own TLS stack. No account or media playback.
    const string ServicePage="""
        <!doctype html><meta charset=utf-8><title>FlowDPI</title><script>
        const json=async url=>{
          const r=await fetch(url,{credentials:'omit',cache:'no-store',redirect:'error'});
          if(!r.ok)throw Error();return r.json();
        };
        const hello=new Promise((ok,fail)=>{
          const ws=new WebSocket('wss://gateway.discord.gg/?v=10&encoding=json');
          ws.onmessage=e=>{ws.close();JSON.parse(e.data).op===10?ok():fail()};
          ws.onerror=fail;
        });
        const image=new Image();
        image.src='https://i.ytimg.com/vi/M7lc1UVf-VE/default.jpg';
        let mask=0,sent=false;
        function send(){if(!sent){sent=true;fetch('mask'+mask.toString(16),{credentials:'omit'}).catch(()=>{})}}
        setTimeout(send,22000);
        Promise.allSettled([
          json('https://discord.com/api/v10/gateway').then(d=>{if(d.url?.startsWith('wss://gateway.discord.gg'))mask|=1}),
          hello.then(()=>mask|=2),
          json('https://www.youtube.com/oembed?url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3DM7lc1UVf-VE&format=json').then(y=>{if(y.type==='video')mask|=4}),
          image.decode().then(()=>{if(image.naturalWidth>0)mask|=8})
        ]).then(send);
        </script>
        """;
    internal static string Page(bool ru,bool flowseal=false)=>$$"""
        <!doctype html><meta charset=utf-8><title>FlowDPI · Edge</title>
        <style>body{background:#101928;color:white;font:18px Segoe UI;margin:9% auto;width:min(90%,720px)}button,a{color:white;background:#235acb;border:none;border-radius:12px;padding:12px;font:inherit;text-decoration:none;cursor:pointer}p{color:#bacbe4;margin-bottom:32px}iframe{max-width:100%}</style>
        <h1>FlowDPI · Edge</h1>
        <p>{{(flowseal?(ru?"Flowseal · без SOCKS5. Маршрут через физический адаптер требует отдельной проверки.":"Flowseal · no SOCKS5. Physical egress requires separate verification."):(ru?"Контрольный запрос прошёл через SOCKS5. Другие соединения не проверены. Остановка прокси закроет это окно.":"The check reached FlowDPI via SOCKS5. Other connections are unverified. Stopping the proxy closes this window."))}}</p>
        <a href="https://discord.com/">Discord</a> <a href="https://www.youtube.com/">YouTube</a>
        <button onclick="start(this)">{{(ru?"Тест видео YouTube":"Test YouTube playback")}}</button>
        <p id="status"></p><div id="player"></div>
        <script>
        const label=document.getElementById('status');
        function report(state,code=""){
          label.textContent={{(ru?"({playing:'Идёт видео',stable:'60 секунд воспроизведения',stalled:'Буферизация более 30 с',error:'Ошибка плеера'})":"({playing:'Playing',stable:'60 seconds played',stalled:'Buffering over 30 s',error:'Player error'})")}}[state];
          fetch(state+code,{credentials:'omit'}).catch(()=>{})
        }
        function start(button){
          button.disabled=true;
          const s=document.createElement('script');s.src='https://www.youtube.com/iframe_api';s.onerror=()=>report('error','Script');document.head.appendChild(s);
        }
        function onYouTubeIframeAPIReady(){
          let timer, waiting, last=0, seconds=0, started=0, tick=0, loaded=false, stable=false;
          new YT.Player('player',{videoId:'M7lc1UVf-VE',playerVars:{origin:location.origin},events:{
            onError:e=>{clearTimeout(waiting);clearInterval(timer);report('error',[2,5,100,101,150,153].includes(e.data)?e.data:'')},
            onStateChange:e=>{
              clearTimeout(waiting);clearInterval(timer);seconds=0;
              if(stable)return;
              if(e.data===3)waiting=setTimeout(()=>{
                if(e.target.getPlayerState()===3)report('stalled')
              },30000);
              if(e.data!==1)return;
              last=e.target.getCurrentTime();started=tick=performance.now();
              timer=setInterval(()=>{
                if(!loaded&&e.target.getVideoLoadedFraction()>0){
                  loaded=true;fetch('buffered',{credentials:'omit'}).catch(()=>{})
                }
                let now=e.target.getCurrentTime(), delta=now-last;last=now;
                const before=seconds;
                const wall=performance.now(), step=(wall-tick)/1000;tick=wall;
                if(delta<=0||delta>step*1.25+0.15||step>2.5||e.target.getPlayerState()!==1||e.target.getPlaybackRate()!==1){
                  seconds=0;started=wall;return;
                }
                seconds+=delta;
                if(before<2&&seconds>=2)report('playing');
                if(seconds>=60&&loaded&&wall-started>=60000){stable=true;report('stable');clearInterval(timer)}
              },1000);
            }
          } });
        }
        </script>
        """;
}
