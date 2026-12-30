#if NATIVE_KIT
using System.Net;
using System.Net.Sockets;
using System.Text;
namespace Flow;

static class KitConsole
{
    [DllImport("kernel32.dll")] static extern bool AllocConsole();
    static string AppDir=>Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    static string Root=>Directory.GetParent(AppDir)!.FullName;
    public static string Archive=>Path.Combine(Root,Flowseal.PackageName);
    static string log="";
    static readonly object logLock=new();
    static void Record(string phase,object data){
        lock(logLock)File.AppendAllText(log,JsonSerializer.Serialize(new{utc=DateTime.UtcNow,phase,data})+Environment.NewLine);
    }
    static bool Prompt(string question){
        Console.WriteLine(question+"  [1 — да, 0 — выход]");
        return Console.ReadKey(true).KeyChar=='1';
    }
    static void Check(bool ok,string label){
        Console.WriteLine((ok?"[OK] ":"[СТОП] ")+label);
        Record("check",new{label,ok});
        if(!ok)throw new InvalidOperationException(label);
    }
    static int Manifest(){
        var lines=File.ReadAllLines(Path.Combine(AppDir,"MANIFEST.sha256"));
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var line in lines){
            if(line.Length<67||line.Substring(64,2)!="  ")throw new InvalidDataException();
            var path=Path.GetFullPath(Path.Combine(AppDir,line[66..]));
            if(!path.StartsWith(AppDir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
               !seen.Add(path)||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
            using var f=File.OpenRead(path);
            if(Convert.ToHexString(SHA256.HashData(f))!=line[..64])throw new InvalidDataException(Path.GetFileName(path));
        }
        foreach(var path in Directory.EnumerateFiles(AppDir,"*",SearchOption.AllDirectories)){
            if(!seen.Contains(path)&&path!=Path.Combine(AppDir,"MANIFEST.sha256"))throw new InvalidDataException(Path.GetFileName(path));
        }
        return lines.Length;
    }
    internal static bool SelfCheck(){
        string stage=Path.Combine(Path.GetTempPath(),"FlowDPI-Test-"+Guid.NewGuid().ToString("N"));
        var bin=Directory.CreateDirectory(Path.Combine(stage,"bin")).FullName;
        var file=Path.Combine(bin,"sample.txt");
        File.WriteAllText(file,"fixture");
        try{KitWorker.ClearStage(stage,[]);return false;}catch(IOException){}
        if(!File.Exists(file))return false;
        KitWorker.ClearStage(stage,[file]);KitWorker.ClearStage(stage,[]);
        return !Directory.Exists(stage);
    }
    internal static bool Ready(string path){
        const string prefix="FlowDPI-Test-";
        var folder=Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)));
        if(folder==null||!folder.StartsWith(prefix,StringComparison.Ordinal)||!Guid.TryParseExact(folder[prefix.Length..],"N",out _))return false;
        if(!EventWaitHandle.TryOpenExisting(@"Local\FlowDPI-"+folder[prefix.Length..]+"-ready",out var signal))return false;
        using(signal)return signal.WaitOne(0);
    }
    internal sealed record Session(string Phase,int Index,string Baseline,int Pid=0,string Driver="",string Profile=KitWorker.Label){
        public bool Stable(){
            if(!KitSystem.Physical(out int current)||current!=Index||KitSystem.Fingerprint()!=Baseline)return false;
            if(Phase=="A")return KitSystem.Free();
            return Pid>0&&EnginePid()==Pid&&KitSystem.Count("ciadpi")+KitSystem.Count("winws")==0&&
                KitSystem.Drivers() is [{State:"Running"} d]&&d.Path==Driver&&Ready(Driver);
        }
    }
    static int EnginePid(){
        var items=Process.GetProcessesByName("winws2");
        try{return items.Length==1?items[0].Id:0;}
        finally{foreach(var p in items)p.Dispose();}
    }
    internal static bool DiscordReply(JsonElement body,bool gateway){
        if(body.ValueKind!=JsonValueKind.Object)return false;
        if(!gateway)return body.TryGetProperty("url",out var url)&&url.ValueKind==JsonValueKind.String&&
            url.GetString() is "wss://gateway.discord.gg" or "wss://gateway.discord.gg/";
        return body.TryGetProperty("op",out var op)&&op.ValueKind==JsonValueKind.Number&&op.TryGetInt32(out int n)&&n==10&&
            body.TryGetProperty("d",out var d)&&d.ValueKind==JsonValueKind.Object&&d.TryGetProperty("heartbeat_interval",out var interval)&&
            interval.ValueKind==JsonValueKind.Number&&interval.TryGetDouble(out double ms)&&ms>0;
    }
    static async Task<bool> Service(Session run,string host,CancellationToken cancel){
        var started=DateTime.UtcNow;
        bool quic=host==YouTubeTrace.Host,ws=host=="gateway.discord.gg",success=false;
        string step=quic?"QUIC support":"DNS";
        string? failure=null;
        int? status=null;
        try{
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(14000);
            var token=limit.Token;
            using var handler=new SocketsHttpHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false};
            if(quic){
                if(!System.Net.Quic.QuicConnection.IsSupported){failure="Unsupported";return false;}
                step="HTTP/3 over QUIC";
                using var http=new HttpClient(handler,false);
                using var req=new HttpRequestMessage(HttpMethod.Get,"https://"+host+"/"){Version=HttpVersion.Version30,VersionPolicy=HttpVersionPolicy.RequestVersionExact};
                using var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token);
                status=(int)res.StatusCode;
                return success=res.Version.Major==3;
            }
            handler.ConnectCallback=async(ctx,ct)=>{
                var ip=(await Dns.GetHostAddressesAsync(host,AddressFamily.InterNetwork,ct)).First();
                if(!YouTubeTrace.Public(ip))throw new IOException();
                step="TCP";
                var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);
                try{
                    await socket.ConnectAsync(ip,443,ct);
                    step="local route";
                    if(LinkCheck.PathFor(((IPEndPoint)socket.LocalEndPoint!).Address)!=SocketPath.Other)throw new IOException();
                    step="TLS";
                    return new NetworkStream(socket,true);
                }catch{socket.Dispose();throw;}
            };
            handler.PlaintextStreamFilter=(ctx,ct)=>{
                step=ws?"WebSocket upgrade":"HTTPS";
                return ValueTask.FromResult(ctx.PlaintextStream);
            };
            using var invoker=new HttpMessageInvoker(handler,false);
            if(ws){
                using var client=new System.Net.WebSockets.ClientWebSocket();
                client.Options.Proxy=null;
                await client.ConnectAsync(new Uri("wss://gateway.discord.gg/?v=10&encoding=json"),invoker,token);
                step="Gateway Hello";
                var buf=new byte[8192];int count=0;
                while(true){
                    var part=await client.ReceiveAsync(buf.AsMemory(count),token);
                    if(part.MessageType!=System.Net.WebSockets.WebSocketMessageType.Text)throw new InvalidDataException();
                    count+=part.Count;
                    if(part.EndOfMessage)break;
                    if(count==buf.Length)throw new InvalidDataException();
                }
                using var hello=JsonDocument.Parse(buf.AsMemory(0,count));
                return success=DiscordReply(hello.RootElement,true);
            }
            bool api=host=="discord.com";
            using var request=new HttpRequestMessage(HttpMethod.Get,"https://"+host+(api?"/api/v10/gateway":"/"));
            using var response=await invoker.SendAsync(request,token);
            status=(int)response.StatusCode;
            if(!api)return success=true;
            step="Discord API";
            if(status!=200)return false;
            await response.Content.LoadIntoBufferAsync(8192,token);
            using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            return success=DiscordReply(json.RootElement,false);
        }catch(Exception e){failure=cancel.IsCancellationRequested?"Cancelled":YouTubeTrace.Reason(e);return false;}
        finally{
            bool valid=!cancel.IsCancellationRequested&&run.Stable();
            Record(run.Phase,new{host,started,step,status,valid,success=valid&&success,failure});
            Console.WriteLine($"{host}: {step} {(!valid?"измерение прервано":success?"OK":failure??"FAIL")}");
        }
    }
    static async Task YouTube(Session run,CancellationToken cancel){
        bool Valid()=>!cancel.IsCancellationRequested&&run.Stable();
        var traces=await YouTubeTrace.RunAll(Valid,cancel);
        foreach(var trace in traces){
            bool ok=trace.Protocol!=null&&trace.SessionValid;
            Record(run.Phase,new{host=YouTubeTrace.Host,step=trace.Step,success=ok,trace});
            Console.WriteLine($"YouTube: TLS {trace.Protocol??"—"}; HTTP {trace.HttpStatus?.ToString()??"—"}; {trace.Step} {(trace.SessionValid?trace.Failure:"прервано")}");
        }
    }
    static async Task<bool> Network(Session run,CancellationToken cancel){
        Record(run.Phase,new{run.Profile,run.Pid,run.Index,run.Baseline});
        if(!run.Stable())return false;
        bool control=await Service(run,"www.microsoft.com",cancel);
        if(!run.Stable()||cancel.IsCancellationRequested)return false;
        await Task.WhenAll(YouTube(run,cancel),Service(run,"discord.com",cancel),
            Service(run,"gateway.discord.gg",cancel),Service(run,YouTubeTrace.Host,cancel));
        bool stable=!cancel.IsCancellationRequested&&run.Stable();
        Record(run.Phase,new{stable,control});
        Console.WriteLine(stable?"Автоматические замеры завершены.":"Замеры прерваны. Результат сессии недействителен.");
        return stable&&control;
    }
    static int TempCount()=>Directory.EnumerateDirectories(Path.GetTempPath(),"FlowDPI-Browser-*").Count();
    internal static bool WaitClean(Func<bool> clean,int attempts=36,int delay=500){
        for(int i=1;i<attempts;i++){
            if(clean())return true;
            Thread.Sleep(delay);
        }
        return clean();
    }
    static void Monitor(int expectedIndex,string baseline){
        using var cancel=new CancellationTokenSource();
        Task<bool>? probes=null;
        Session? active=null;
        using var gui=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--kit-app"){UseShellExecute=false,WorkingDirectory=AppDir})!;
        Console.WriteLine("В FlowDPI откройте Настройки → Flowseal → Начать тест (UAC). Для остановки нажмите Остановить и выйдите через трей.");
        var clock=Stopwatch.StartNew();
        TimeSpan? live=null;
        bool warned=false,observedStop=false;
        try{
        while(!gui.HasExited&&clock.Elapsed.TotalSeconds<400){
            var drivers=KitSystem.Drivers();
            int pid=EnginePid();
            bool running=drivers.Length==1&&drivers[0].State=="Running"&&
                drivers[0].Path.StartsWith(KitSystem.Root+@"\FlowDPI-Test-",StringComparison.OrdinalIgnoreCase)&&
                drivers[0].Path.EndsWith(@"\bin\WinDivert64.sys",StringComparison.OrdinalIgnoreCase)&&pid>0&&Ready(drivers[0].Path);
            Record("B",new{running,driverCount=drivers.Length,stage=KitSystem.Staged(),sockets=KitSystem.Sockets()});
            if(!KitSystem.Physical(out int current)||current!=expectedIndex||KitSystem.Count("ciadpi")!=0)throw new IOException("Изменился маршрут или обнаружен второй движок. Остановите тест.");
            if(active!=null&&(!running||active.Pid!=pid||active.Driver!=drivers[0].Path||KitSystem.Fingerprint()!=baseline)){
                if(!cancel.IsCancellationRequested)Record("B",new{sessionEnded=true,interrupted=probes?.IsCompleted!=true});
                cancel.Cancel();
            }
            if(running&&live==null){
                live=clock.Elapsed;
                Console.WriteLine("WinDivert работает. Проверьте YouTube 60 с, Discord и голос. Остановите тест до 240-й секунды.");
                active=new Session("B",expectedIndex,baseline,pid,drivers[0].Path);
                Console.WriteLine("Дождитесь завершения автоматических замеров перед остановкой.");
                probes=Network(active,cancel.Token);
            }
            if(live!=null&&clock.Elapsed-live.Value>TimeSpan.FromSeconds(225)&&!warned){
                Console.WriteLine("Остановите тест и выйдите из FlowDPI.");warned=true;
            }
            if(live!=null&&KitSystem.Free()){observedStop=true;break;}
            if(live==null&&clock.Elapsed.TotalSeconds>95)break;
            Thread.Sleep(1000);
        }
        }finally{
            cancel.Cancel();
            if(probes!=null)Record("B",new{controlAndSessionValid=probes.GetAwaiter().GetResult()});
        }
        if(!gui.HasExited){
            if(observedStop)gui.CloseMainWindow();
            if(!gui.WaitForExit(6000)){
                Console.WriteLine("Выйдите из FlowDPI через трей. Ожидаю завершения окна до 60 секунд.");
                gui.WaitForExit(60000);
            }
        }
        Record("B",new{guiExited=gui.HasExited,exitCode=gui.HasExited?(int?)gui.ExitCode:null,observedStart=live!=null,observedStop=observedStop||live!=null&&KitSystem.Free()});
        if(live==null)throw new IOException("Запуск драйвера не подтверждён.");
        if(!gui.HasExited||gui.ExitCode!=0)throw new IOException("Не подтверждён штатный выход FlowDPI.");
        if(probes?.Result!=true)throw new IOException("Сессия прервана или контрольный запрос не прошёл.");
    }
    public static int Run(bool offline=false){
        if(!offline&&AllocConsole()){
            Console.OutputEncoding=Encoding.UTF8;
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});
            Console.SetIn(new StreamReader(Console.OpenStandardInput()));
        }
        if(!offline)Console.Title="FlowDPI 0.9.2";
        Console.WriteLine("FlowDPI 0.9.2 • "+KitWorker.Label+" • без PowerShell");
        try{
            if(KitSystem.Admin||new DriveInfo(Path.GetPathRoot(AppDir)!).DriveType!=DriveType.Fixed)
                throw new IOException("Скопируйте папку на локальный диск и запустите без прав администратора.");
            var folder=Directory.CreateDirectory(Path.Combine(Root,"Evidence"));
            if(folder.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException();
            log=Path.Combine(folder.FullName,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]+".jsonl");
            Console.WriteLine("Журнал: Evidence\\"+Path.GetFileName(log));
            Record("identity",new{version=typeof(KitWorker).Assembly.GetName().Version?.ToString(),assemblySha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(typeof(KitWorker).Assembly.Location)))});
            int files=Manifest();
            Check(files>0,"Файлы программы: "+files);
            Check(KitWorker.Verify(File.Exists(Flowseal.PackagePath)?Flowseal.PackagePath:Archive)==41,"Официальный архив Flowseal 2.0.0");
            Check(File.Exists(Path.Combine(Environment.SystemDirectory,"winsqlite3.dll"))&&OperatingSystem.IsWindowsVersionAtLeast(10,0,17763)&&RuntimeInformation.OSArchitecture==Architecture.X64,"Windows x64 и SQLite");
            Check(KitSystem.Defender(),"Defender и защита в реальном времени");
            bool physical=KitSystem.Physical(out int index,out string detail);
            Record("local",new{index,physical,detail,externalRoute="unverified",defender=KitSystem.Defender(),drivers=KitSystem.Drivers().Length,baseline=KitSystem.Fingerprint(),sockets=KitSystem.Sockets()});
            if(offline)return physical?0:3;
            Check(physical,detail);
            Check(KitSystem.Free()&&KitSystem.Count("FlowDPI")==1,"Нет движков, драйверов, второй копии или неизвестных файлов сеанса");
            var oldStages=KitSystem.Stages().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var baseline=KitSystem.Fingerprint();int temp=TempCount();
            Record("A",new{profile=KitWorker.Label,index,build=Environment.OSVersion.Version.Build,baseline,temp,externalRoute="unverified"});
            if(!Prompt("На ПК и шлюзе нет VPN и прокси? Начать проверку DNS, TCP и TLS?"))return 0;
            Check(Network(new Session("A",index,baseline),CancellationToken.None).GetAwaiter().GetResult(),"Контрольный IPv4, HTTPS и стабильность сети");
            Console.WriteLine("Сравните с работой YouTube и Discord без движка. Внешний путь проверяется отдельно на шлюзе.");
            if(!Prompt("Открыть FlowDPI для ручного теста?"))return 0;
            try{Monitor(index,baseline);}
            finally{
                Console.WriteLine("Проверка завершения сеанса...");
                bool settled=WaitClean(()=>KitSystem.Count("FlowDPI")==1&&KitSystem.Free()&&temp==TempCount());
                int otherFlowDpi=KitSystem.Count("FlowDPI")-1;
                int winws=KitSystem.Count("winws"),winws2=KitSystem.Count("winws2"),bye=KitSystem.Count("ciadpi");
                int drivers=KitSystem.Drivers().Length;
                bool stage=KitSystem.Staged()||KitSystem.Stages().Any(path=>!oldStages.Contains(path));
                bool free=otherFlowDpi==0&&winws+winws2+bye+drivers==0&&!stage;
                bool defender=KitSystem.Defender(),same=KitSystem.Fingerprint()==baseline&&KitSystem.Physical(out int after)&&after==index;
                bool clean=temp==TempCount();
                Record("C",new{free,defender,same,clean,settled,otherFlowDpi,winws,winws2,bye,drivers,stage});
                if(!free)Console.WriteLine($"Осталось: FlowDPI={otherFlowDpi}, winws={winws}, winws2={winws2}, ByeDPI={bye}, драйверов={drivers}, папка={stage}");
                Check(free&&defender&&same&&clean,"Остановка, временные папки, Defender и сеть");
            }
            Console.WriteLine("Заполните RESULTS.txt. Верните файл и папку Evidence.");
            return 0;
        }catch(Exception e){
            Console.WriteLine("Проверка остановлена: "+e.Message);
            if(log.Length>0)try{Record("error",new{type=e.GetType().Name});}catch{}
            return 1;
        }finally{if(!offline){Console.WriteLine("Нажмите Enter, чтобы закрыть окно.");Console.ReadLine();}}
    }
}
#endif
