namespace Flow;

class Tests
{
#if NATIVE_KIT
    static async Task AltHealthTests(){
        static void Pass(bool ok,string label){
            if(!ok)throw new Exception(label);
            Console.WriteLine("PASS "+label);
        }
        var alt=new Flowseal();
        alt.Configure(Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP")!);
        int reads=0,recovery=0;
        var both=new Sample(true,true,false,false,false,false,null,Ws:false,TubeDns:true,CdnDns:true,OEmbed:false);
        Func<CancellationToken,Task<Sample>> collect=Probes.Run;
        var core=new Core(new Memory(),[alt],t=>{reads++;return collect(t);},()=>{},(ph,_)=>{if(ph==Phase.Recover)recovery++;}){Id="0101010101010101"};
        using var limit=new CancellationTokenSource(40000);
        var t=limit.Token;
        string? prior=Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE");
        Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE","long");
        await Lab.Start();
        try{
            Pass((await Probes.Run(t)).Good,"loopback baseline HTTPS and Gateway");
            Lab.OEmbedStatus=403;
            Pass(await core.SmartMeasure(t)==false&&core.RecentDirectFailure()&&reads==2,"confirmed direct failure reusable");
            core.Id="0202020202020202";
            Pass(!core.RecentDirectFailure(),"different network invalidates direct result");
            var clock=Stopwatch.StartNew();
            await core.TrialRun(alt,t,async token=>{
                Console.WriteLine($"stub ready {clock.ElapsedMilliseconds}ms");
                Lab.HelloDelay=250;Lab.WebDelay=250;reads=0;clock.Restart();
                var first=core.AltHealth(token);
                try{await core.AltHealth(token);throw new Exception("overlap");}
                catch(InvalidOperationException e) when(e.Message=="busy"){}
                Pass(await first==null&&reads==1&&core.Last is {Discord:true,YoutubeFailure:"oEmbed · HTTP 403"}&&core.Verified==Phase.Limited,"one partial check, Discord retained, no overlap");
                Console.WriteLine($"partial {clock.ElapsedMilliseconds}ms");
                Lab.HelloDelay=0;Lab.WebDelay=0;
                Pass(await core.AltHealth(token)==null&&core.Repairs==0&&recovery==0&&alt.Healthy(),"persistent single service failure keeps engine");
                Lab.OEmbedStatus=0;
                Pass(await core.AltHealth(token)==true&&core.Verified==Phase.Online,"fresh full confirmation");
                Lab.FailGateway=true;
                Pass(await core.AltHealth(token)==null&&core.Last?.Youtube==true&&core.Verified==Phase.Limited,"Discord failure preserves YouTube");
                Lab.FailGateway=false;
                Pass(Core.RetrySeconds(0)==10&&Core.RetrySeconds(1)==20&&Core.RetrySeconds(2)==60,"backoff capped");
                reads=0;
                collect=async ct=>{if(reads>=3)await Task.Delay(Timeout.Infinite,ct);return both;};
                clock.Restart();
                Pass(await core.AltHealth(token)==null&&reads==3&&recovery==1&&core.Last==null&&alt.Healthy(),"bounded recovery timeout");
                Console.WriteLine($"deadline {clock.ElapsedMilliseconds}ms");
                core.ResetBudget();
                using var stop=CancellationTokenSource.CreateLinkedTokenSource(token);
                reads=0;
                var pending=core.AltHealth(stop.Token);
                while(recovery!=2&&!pending.IsCompleted)await Task.Delay(10,token);
                clock.Restart();stop.Cancel();
                try{await pending;throw new Exception("cancellation");}catch(OperationCanceledException){}
                Pass(recovery==2&&alt.Healthy(),"cancel recovery during backoff");
                Console.WriteLine($"cancel {clock.ElapsedMilliseconds}ms");
                collect=_=>Task.FromResult(both);
                Pass(await core.AltHealth(token)==false&&recovery==2,"no repeated recovery after exhausted budget");
                clock.Restart();
            });
            Pass(!alt.Healthy()&&!alt.Blocked&&core.Stage==Stage.Idle,"clean test shutdown");
            Console.WriteLine($"shutdown {clock.ElapsedMilliseconds}ms");
        }finally{
            Lab.OEmbedStatus=Lab.HelloDelay=Lab.WebDelay=0;Lab.FailGateway=false;
            Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE",prior);await Lab.Stop();
        }
    }
#endif
    internal static int FreePort(){
        using var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
    static async Task RealProxy(Action<bool,string> check,bool video){
        var engine=new ByeDpi();
        var point=new ProxyEndpoint("127.0.0.1",FreePort());
        var plan=new Plan(ByeDpi.Id,"standard",3);
        engine.Configure(point);
        check(engine.Detect()==Fault.None,"pinned source build present");
        using var limit=new CancellationTokenSource(video?540000:120000);
        var t=limit.Token;
        var timer=Stopwatch.StartNew();
        try{
            await engine.Initialize(plan,t);
            await engine.Start(plan,t);
            Console.WriteLine("start ms "+timer.Elapsed.TotalMilliseconds);
            check(engine.Healthy()&&!point.Available(),"owned loopback listener");
            timer.Restart(); await ByeDpi.Greet(point,t);
            Console.WriteLine("greet ms "+timer.Elapsed.TotalMilliseconds);
            var other=new ByeDpi();other.Configure(point);
            try{await other.Initialize(plan,t);throw new Exception();}
            catch(EngineException e){check(e.Kind==Fault.Port,"port collision");}
            finally{await other.Cleanup();}
            timer.Restart();
            var sample=await engine.Measure(_=>throw new Exception("direct fallback"),t);
            Console.WriteLine("SOCKS result "+sample+" elapsed ms="+timer.Elapsed.TotalMilliseconds);
            check(sample.Good,"real proxy TLS HTTPS and WSS");
            check(await Probes.Media(new SocksRoute(point),t),"MP4 range parser via SOCKS5 fixture");
            check(await Probes.Cdn(new SocksRoute(point),t)==200,"routed CDN HEAD");
            foreach(var id in Enum.GetValues<BrowserId>()){
                if(!new BrowserRoute(id).Installed)continue;
                foreach(bool direct in new[]{true,false}){
                    using var route=new BrowserRoute(id);
                    using var end=CancellationTokenSource.CreateLinkedTokenSource(t);
                    var run=route.Run(engine,false,end.Token,checkOnly:true,direct:direct);
                    await run;
                    Console.WriteLine($"{id} direct={direct} proof={route.LastProof} ms={route.LastMs}");
                    if(!direct)check(route.OwnedRequests==2&&route.Acknowledged&&route.Remote is {Ok:true,RouteVerified:true,Http:200},id+" two owned requests and TLS relay acknowledgement");
                    bool ok=route.LastProof==(direct?RouteProof.Direct:RouteProof.Proxied);
                    end.Cancel();await run;
                    check(ok&&!route.Running,id+(direct?" direct route detected":" forwarded via owned SOCKS5"));
                }
            }
            if(Enum.GetValues<BrowserId>().All(id=>new BrowserRoute(id).Installed)){
                using var stop=CancellationTokenSource.CreateLinkedTokenSource(t);
                using var edge=new BrowserRoute();
                using var chrome=new BrowserRoute(BrowserId.Chrome);
                var both=Task.WhenAll(edge.Run(engine,true,stop.Token),chrome.Run(engine,false,stop.Token));
                for(int i=0;i<420&&(edge.Proof==RouteProof.Checking||chrome.Proof==RouteProof.Checking);i++)await Task.Delay(50,t);
                bool routed=edge.Proof==RouteProof.Proxied&&chrome.Proof==RouteProof.Proxied;
                stop.Cancel();await both;
                check(routed&&!edge.Running&&!chrome.Running&&engine.Healthy(),"simultaneous browsers and isolated cleanup");
            }
            if(video)foreach(var id in Enum.GetValues<BrowserId>())foreach(bool direct in new[]{true,false}){
                if(!new BrowserRoute(id).Installed)continue;
                using var route=new BrowserRoute(id);
                using var end=CancellationTokenSource.CreateLinkedTokenSource(t);
                var run=route.Run(engine,false,end.Token,direct:direct,playback:true);
                for(int i=0;i<220&&!run.IsCompleted&&route.Video is not (Playback.Sustained or Playback.Error);i++)await Task.Delay(500,t);
                Console.WriteLine($"{id} YouTube direct={direct} proof={route.Proof} loaded={route.Buffered} video={route.Video} error={route.PlayerError}");
                end.Cancel();await run;
            }
            using var native=Process.GetProcessById(engine.Pid!.Value);
            async Task Profile(bool load){
                native.Refresh();var start=native.TotalProcessorTime;timer.Restart();
                if(load){
                    for(int i=0;i<150;i++)if(!(await engine.Measure(_=>throw new Exception(),t)).Good)throw new Exception("probe");
                }else await Task.Delay(1800,t);
                native.Refresh();
                Console.WriteLine($"load={load} elapsed={timer.Elapsed.TotalMilliseconds} cpu={100*(native.TotalProcessorTime-start).TotalSeconds/timer.Elapsed.TotalSeconds/Environment.ProcessorCount}% ws={native.WorkingSet64} private={native.PrivateMemorySize64}");
            }
            await Profile(false);await Profile(true);
            timer.Restart();await engine.Stop();await engine.Cleanup();
            Console.WriteLine("shutdown ms "+timer.Elapsed.TotalMilliseconds);
            check(point.Available()&&!engine.Healthy(),"port released");
            using(var stalled=new System.Net.Sockets.TcpListener(point.Address)){
                stalled.Start();
                check(!engine.Healthy(),"stale listener is not the engine");
                using var hang=new CancellationTokenSource(500);
                try{await ByeDpi.Greet(point,hang.Token);throw new Exception("hung listener accepted");}
                catch(OperationCanceledException){check(hang.IsCancellationRequested,"unresponsive listener deadline");}
            }
            check(!await Probes.Media(new SocksRoute(point),t),"media route fails closed");
            check(await Probes.Cdn(new SocksRoute(point),t)==null,"no CDN direct fallback");
            var noRoute=await Probes.Routed(new SocksRoute(point),t);
            check(!noRoute.Site&&!noRoute.Tube&&noRoute.Ws==false,"no direct fallback after shutdown");
            var exited=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            engine.Lost+=()=>exited.TrySetResult();
            await engine.Initialize(plan,t);await engine.Start(plan,t);
            using var proc=Process.GetProcessById(engine.Pid!.Value);
            proc.Kill();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(4));
            check(!engine.Healthy()&&engine.LastFault==Fault.Exited,"external termination detected");
        }finally{await engine.Cleanup();}
        engine.Configure(new("127.0.0.2",FreePort()));
        var memory=new Memory();
        var core=new Core(memory,engine,Probes.Run,()=>{},(_,_)=>{}){Id="1234567890123456"};
        try{
            check(await core.Explicit(ByeDpi.Id,t)&&core.Verified==Phase.Online&&memory.Log.Count>0,"verified proxy history");
            Lab.FailGateway=true;
            check(!await core.Explicit(ByeDpi.Id,t)&&core.Last?.Gateway==false,"proxy observes HTTP 503");
            Lab.FailGateway=false;
            check(await core.Explicit(ByeDpi.Id,t)&&core.Verified==Phase.Online,"proxy recovers");
            var saved=core.Current;

            // Establish the other profile with real isolated requests before recovery.
            await core.Stop();
            core.Id=memory.Network();
            var timer2=Stopwatch.StartNew();
            check(await core.Compare(engine.Endpoint,t)==2&&memory.Log.Count(x=>x.Trial)==2&&engine.Endpoint.Available(),"isolated profile comparison");
            Console.WriteLine($"compare ms={timer2.Elapsed.TotalMilliseconds}");
            check(memory.Readings.Count==36&&memory.Readings.All(x=>x.Valid()&&x.Ok&&x.Http==200)&&memory.Readings.Count(x=>x.RouteVerified==true)==24,"verified staged readings over real TLS");
            check(memory.Readings.GroupBy(x=>x.Profile).All(g=>g.Count(x=>x.Round>0)==9&&g.Count(x=>x.Round==0)==3),"equal measured samples plus warm-up");
            Lab.FailGateway=true;
            var error=await new Validation(core.Id).Measure(Target.Discord,0,"baseline",null,t);
            Lab.FailGateway=false;
            check(error is {Error:Failure.Server,Http:503,Tcp:true,Tls:true,Ok:false},"HTTP 503 distinct from TLS failure");
            check(await core.Explicit(ByeDpi.Id,t)&&core.Current.Profile=="standard"&&memory.Log.Where(x=>x.Trial).All(x=>x.Result==Outcome.AlreadyDirect&&x.WorkingKiB>0&&x.CpuMs>=0),"neutral trials retain standard with measured resources");
            saved=core.Current;
            Lab.FailNext=2;
            timer2.Restart();
            check(await core.Repair(saved,false,t)&&core.RolledBack&&core.Current==saved&&core.Verified==Phase.Online,"failed alternate rollback on wire");
            Console.WriteLine($"rollback ms={timer2.Elapsed.TotalMilliseconds}");
            check(memory.Log.Last().Reason==RepairCause.Rollback&&memory.Log.Last().Ok,"rollback cause preserved");
            check(timer2.ElapsedMilliseconds>=1500,"recovery cooldown");
            check(!await core.Repair(saved,false,t)&&core.Repairs==1,"one repair per session");
            await core.Stop();core.ResetBudget();
            check(await core.Explicit(ByeDpi.Id,t),"new proxy session");
            saved=core.Current;
            using var dead=Process.GetProcessById(engine.Pid!.Value);
            dead.Kill();await dead.WaitForExitAsync(t);
            timer2.Restart();
            check(await core.Repair(saved,true,t)&&core.Verified==Phase.Online&&engine.Pid!=dead.Id&&memory.Log.Last().Recovery,"crash recovery revalidated");
            Console.WriteLine($"repair ms={timer2.Elapsed.TotalMilliseconds}");
        }finally{Lab.FailGateway=false;await core.Stop();}
        check(engine.Endpoint.Available()&&core.Current==Plan.Direct,"explicit stop releases alternate address");
        var smart=new Core(new Memory(),engine,Probes.Run,()=>{},(_,_)=>{}){Id="AABBCCDDEEFF0011"};
        try{
            check(await smart.Explicit(ByeDpi.Id,t)&&smart.Alive&&smart.Remembered()==null,"manual ByeDPI excluded from Smart memory");
            var saved=smart.Current;
            Lab.FailGateway=true;
            check(!await smart.Monitor(t)&&smart.Current==saved&&smart.Alive,"manual monitor preserves active proxy");
            Lab.FailGateway=false;
            check(await smart.Monitor(t)&&smart.Current==saved,"manual monitor detects service recovery");
        }finally{Lab.FailGateway=false;await smart.Stop();}
        check(engine.Endpoint.Available()&&!engine.Healthy(),"manual mode releases local endpoint");
    }
    class Fake : IEngine
    {
        public Capabilities Capabilities {get;init;}=new("test",3,["Split","Reverse"],false);
        public Fault Availability=Fault.None;
        public bool? Registered;
        public bool FailInit,FailStop;
        public int Cleaned,Initialized;
        public Fault Detect()=>Availability;
        public Fault Validate(Plan p)=>Capabilities.Supports(p)?Availability:Fault.Arguments;
        public bool Ready, Conflict;
        public AdapterReport Diagnostics()=>new(Availability,Registered,Conflict,Ready);
        public Task Initialize(Plan p,CancellationToken t){
            t.ThrowIfCancellationRequested();Initialized++;
            if(FailInit)throw new EngineException(Fault.Worker);
            return Task.CompletedTask;
        }
        public bool Healthy()=>Alive;
        public Task<Sample> Measure(Func<CancellationToken,Task<Sample>> direct,CancellationToken t)=>direct(t);
        public Task Cleanup(){Cleaned++;Alive=false;return Task.CompletedTask;}
        public bool Alive { get; set; }
        public List<Mode> Started = [];
        public bool Fail;
        public Mode Reject;
        public Task Start(Plan plan, CancellationToken t)
        {
            Mode m=Enum.TryParse<Mode>(plan.Profile,out var value)?value:Mode.Split;
            Started.Add(m); Alive = true;
            if(m==Reject)throw new EngineException(Fault.Arguments);
            if (Fail) throw new IOException();
            return Task.CompletedTask;
        }
        public Task Stop() { if(FailStop)throw new IOException();Alive = false; return Task.CompletedTask; }
    }
    static async Task AdapterTests(Action<bool,string> check,Sample good,Sample bad,string id){
        var a=new Fake{Capabilities=new("alpha",1,["main"],false)};
        var b=new Fake{Capabilities=new("beta",3,["main"],true)};
        var first=new Plan("alpha","main",1);
        var second=new Plan("beta","main",1);
        var adapters=new Adapters([a,b]);
        check(adapters.Candidates(1).SequenceEqual([first]),"driver status unknown excluded");
        b.Registered=false;
        try{await adapters.Start(second,default);throw new Exception();}
        catch(EngineException e){check(e.Kind==Fault.DriverMissing&&b.Initialized==0,"missing driver before initialization");}
        b.Registered=true;
        check(!adapters.Candidates(2).Any(),"service registration does not prove readiness");
        b.Ready=true;b.Conflict=true;
        check(!adapters.Candidates(2).Any(),"reported conflict excludes adapter");
        b.Conflict=false;
        check(adapters.Candidates(2).Single().Adapter=="beta","service capability selection");
        check(!adapters.Candidates(4).Any(),"reject unknown service");
        b.Availability=Fault.Integrity;
        check(!adapters.Candidates(2).Any(),"invalid dependency excluded");
        b.Availability=Fault.None;
        try{_ = new Adapters([a,a]);throw new Exception();}
        catch(ArgumentException){check(true,"duplicate adapter rejected");}
        a.FailInit=true;
        try{await adapters.Start(first,default);throw new Exception();}
        catch(EngineException e){check(e.Kind==Fault.Worker&&a.Cleaned==1&&adapters.Stage==Stage.Idle,"partial initialization cleaned");}
        a.FailInit=false;
        await adapters.Start(first,default);
        check(!adapters.Active&&adapters.Stage==Stage.Checking,"started does not mean verified");
        try{await adapters.Start(second,default);throw new Exception();}
        catch(EngineException e){check(e.Kind==Fault.Conflict&&!b.Alive,"second start rejected");}
        a.FailStop=true;
        try{await adapters.Stop();throw new Exception();}
        catch(EngineException e){check(e.Kind==Fault.Cleanup&&adapters.Stage==Stage.CleanupFailed&&a.Cleaned==2,"cleanup attempted after stop failure");}
        a.FailStop=false;
        await adapters.Stop();
        check(adapters.Stage==Stage.Idle&&!a.Alive,"cleanup retry");
        var m=new Memory();
        Queue<Sample> readings=new([bad,bad,bad,good,good]);
        var core=new Core(m,[a,b],t=>Task.FromResult(readings.Dequeue()),()=>{},(_,_)=>{}){Id=id};
        check(await core.Cycle(false,default)&&core.Current==second&&!a.Alive&&b.Alive,"switch to compatible second engine");
        var history=m.History(id,second);
        check(history.Successes==1&&history.Samples==1&&history.Weight==0.2&&m.History(id,first).Successes==0,"separate confidence by adapter");
        check(m.History("1111111111111111",second).Samples==0,"separate networks");
        int starts=b.Started.Count;
        readings=new([good]);
        check(await core.Monitor(default)&&b.Started.Count==starts,"healthy engine retained");
        readings=new([bad,bad,bad,bad,good,good]);
        check(await core.Cycle(true,default)&&core.Current==second&&b.Started.Count==starts+1,"cross-adapter rollback restores identity");
        await core.Stop();
        check(!a.Alive&&!b.Alive&&core.Snapshot==null&&core.Stage==Stage.Idle,"session shutdown");
        readings=new([bad,bad,good,good]);
        check(await core.Cycle(false,default)&&core.Current==second,"historical priority across adapters");
        await core.Stop();
        a.Reject=Mode.Split;
        readings=new([bad,bad,good,good]);
        var fallback=new Core(new Memory(),[a,b],t=>Task.FromResult(readings.Dequeue()),()=>{},(_,_)=>{});
        check(await fallback.Cycle(false,default)&&fallback.Current==second&&!a.Alive,"rejected profile does not prevent second adapter");
        await fallback.Stop();
        var many=new Fake{Capabilities=new("bounded",3,["a","b","c","d"],false)};
        var bound=new Core(new Memory(),many,t=>Task.FromResult(bad),()=>{},(_,_)=>{});
        check(!await bound.Cycle(false,default)&&many.Started.Count==3&&many.Cleaned==3,"three candidates maximum");
        var legacy=JsonSerializer.Deserialize<Observation>("{\"Id\":\"1234567890123456\",\"Strategy\":1,\"Mask\":1,\"Ok\":true}")!;
        check(legacy.Key.Adapter=="legacy"&&legacy.Key!=first,"legacy observations remain isolated");
    }
    static void SmartTests(){
        static void Expect(bool ok,string name){
            if(!ok)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        var alt=Flowseal.Trial;
        var direct=Plan.Direct;
        var pathDb=Path.Combine(Path.GetTempPath(),"FlowDPI-"+Guid.NewGuid().ToString("N")+".db");
        try{
            var db=new Store(pathDb);
            var prefs=db.Load();
            Expect(prefs.Smart&&!prefs.UseProxy&&prefs.LaunchTarget==null,"new database defaults to Smart without proxy");
            prefs.UseProxy=true;prefs.Smart=false;db.Save(prefs);
            Expect(db.Load() is {Smart:false,UseProxy:true},"manual mode persists separately");
        }finally{File.Delete(pathDb);}
        Expect(Core.SmartChoice(direct,true,true)==direct,"direct takes priority");
        Expect(Core.SmartChoice(direct,null,true)==direct,"unknown state never starts an engine");
        Expect(Core.SmartChoice(direct,false,false)==null,"no unverified fallback");
        Expect(Core.SmartChoice(direct,false,true)==alt,"ALT12 only candidate");
        Expect(Core.SmartChoice(alt,true,true)==alt&&Core.SmartChoice(alt,null,true)==alt,"retain healthy or inconclusive ALT12");
        Expect(Core.SmartChoice(alt,false,true)==direct,"rollback target direct");
        var bye=new ByeDpi();
        foreach(var name in bye.Capabilities.Profiles){
            try{Core.SmartChoice(new(ByeDpi.Id,name,3),false,true);throw new Exception("unexpected automatic proxy");}
            catch(EngineException e) when(e.Kind==Fault.Conflict){}
        }
        Expect(bye.Detect()==Fault.None&&bye.Capabilities.ExplicitOnly,"verified manual ByeDPI only");
        var memory=new Memory();
        var core=new Core(memory,new IEngine[]{bye,new Flowseal()},_=>throw new Exception("unexpected probe"),()=>{},(_,_)=>{});
        var localId=memory.Network();
        Expect(localId.Length==16&&localId==memory.Network()&&localId.All(Uri.IsHexDigit),"local route fingerprint stable and opaque");
        Expect(localId!=new Memory().Network(),"per-install salt");
        // Isolated input rows exercise statistics only. No learning or database writes.
        core.Id=localId;
        Observation Row(Plan plan,int? ms,int affected,bool ok=true)=>new(localId,Mode.Direct,plan.Mask,ok,ms,false,DateTime.UtcNow,plan.Adapter,plan.Profile,Affected:affected);
        memory.Log.AddRange([Row(direct,80,0),Row(direct,120,0),Row(direct,100,0),Row(alt,200,0),
            Row(alt,250,1),Row(alt,null,2,false),Row(alt,1,0) with{Trial=true},Row(alt,2,0) with{Id="other"}]);
        var stats=core.HistoryFor(localId,alt);
        Expect(stats==new Core.Trend(3,1,1,225)&&stats.Interval(210)==60,"persistent vs transient and median, scoped by network and path");
        Expect(core.HistoryFor(localId,direct).Interval(110)==120&&core.HistoryFor(localId,direct).Interval(700)==45,"adaptive cadence and latency rise");
        Expect(core.Remembered()==alt,"failed check cannot replace verified configuration");
        core.Id="new";
        Expect(core.Remembered()==null,"no cross-network selection");
        memory.Log.Clear();
        Expect(core.Current==direct&&!core.BeginAltRecovery()&&!core.Alive,"idle cannot recover or elevate");
        Expect(!core.Reports.Any(x=>x.Info.Id=="flowseal"&&!x.Info.ExplicitOnly),"Flowseal requires manual consent");
#if YT_ALT12
        var path=Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP")!;
        Expect(KitWorker.Verify(path)==41&&KitWorker.Isolated(path),"protected profile and official archive");
        var request=Flowseal.Request(path,Guid.NewGuid().ToString("N"),true);
        Expect(request.ArgumentList[0]=="--flowseal-smart"&&request.Verb=="runas","smart request specification only");
#endif
    }
    public static async Task<int> Run(string[] args)
    {
        static Process Child(string cmd)=>Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--test "+cmd){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})!;
#if NATIVE_KIT
        if(args.Contains("--auto-setup")){
            static void Check(bool ok,string name){
                if(!ok)throw new Exception(name);
                Console.WriteLine("PASS "+name);
            }
            var root=Directory.CreateTempSubdirectory("FlowDPI-Setup-");
            var target=Path.Combine(root.FullName,"engines",Flowseal.PackageName);
            var sidecar=Path.Combine(root.FullName,Flowseal.PackageName);
            var alt=new Flowseal();
            try{
                var db=new Store(Path.Combine(root.FullName,"profile.db"));
                var prefs=db.Load();
                Check(prefs.Smart&&!prefs.PreferDirect&&!prefs.UseProxy&&prefs.LaunchTarget==null,"fresh profile selects ALT12");
                prefs.PreferDirect=true;db.Save(prefs);
                Check(db.Load().PreferDirect,"optional direct-first setting persists");
                async Task Reject(Func<CancellationToken,Task<byte[]>> fetch,Fault expected){
                    try{await alt.EnsurePackage(sidecar,target,default,fetch);throw new Exception("accepted unexpected download");}
                    catch(EngineException e) when(e.Kind==expected){}
                    Check(!File.Exists(target)&&alt.Archive==null&&!alt.Healthy(),"no launch or cache on "+expected);
                }
                await Reject(_=>throw new HttpRequestException(),Fault.Download);
                await Reject(_=>throw new TaskCanceledException(),Fault.Timeout);
                await Reject(_=>Task.FromResult(new byte[1795254]),Fault.Integrity);
                using var stop=new CancellationTokenSource();
                try{
                    await alt.EnsurePackage(sidecar,target,stop.Token,t=>{
                        stop.Cancel();return Task.FromCanceled<byte[]>(t);
                    });
                    throw new Exception("ignored cancellation");
                }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
                Check(!File.Exists(target)&&alt.Archive==null,"cancel preparation");
                await alt.EnsurePackage(sidecar,target,default,Flowseal.FetchPackage);
                Check(alt.Archive==target&&KitWorker.Verify(target)==41,"official release download, SHA and profile");
                var restarted=new Flowseal();
                await restarted.EnsurePackage(sidecar,target,default,_=>throw new Exception("unexpected download"));
                Check(restarted.Archive==target,"offline restart without import");
                var bytes=File.ReadAllBytes(target);
                File.WriteAllText(target,"damaged");
                await restarted.EnsurePackage(sidecar,target,default,_=>Task.FromResult(bytes));
                Check(KitWorker.Verify(target)==41&&Directory.GetFiles(Path.GetDirectoryName(target)!).Length==1,"verified repair, no leftovers");
                var setupCore=new Core(prefs,[restarted],_=>throw new Exception("unexpected probe"),()=>{},(_,_)=>{});
                using var limit=new CancellationTokenSource(10000);
                await setupCore.TrialRun(restarted,limit.Token,_=>{
                    Check(restarted.State==AltState.Running&&restarted.Healthy(),"test worker after provisioning");
                    return Task.CompletedTask;
                });
                Check(!restarted.Healthy()&&!restarted.Blocked&&restarted.State==AltState.Stopped,"worker stopped after connection");
                return 0;
            }finally{root.Delete(true);}
        }
        if(args.Contains("--alt-health")){
            await AltHealthTests();
            return 0;
        }
        if(args.Contains("--alt-life")){
            static void CheckLife(bool pass,string name){
                if(!pass)throw new Exception(name);
                Console.WriteLine("PASS "+name);
            }
            static async Task ExpectFault(Task task,Fault expected){
                try{await task;throw new Exception("expected "+expected);}
                catch(EngineException e) when(e.Kind==expected){}
            }
            var alt=new Flowseal();
            alt.Configure(Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP")!);
            var lifecycle=new Core(new Memory(),[alt],_=>throw new Exception("no network"),()=>{},(_,_)=>{});
            var states=new List<AltState>();
            alt.Changed=()=>states.Add(alt.State);
            string? old=Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE");
            try{
                Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE","cancel");
                await ExpectFault(lifecycle.TrialRun(alt,default),Fault.ApprovalCancelled);
                CheckLife(states.Contains(AltState.AwaitingUac)&&!states.Contains(AltState.Running)&&alt.State==AltState.Stopped&&!alt.Blocked,"UAC 1223 cancellation and cleanup");
                Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE","crash");
                states.Clear();
                await ExpectFault(lifecycle.TrialRun(alt,default),Fault.Exited);
                CheckLife(states.Contains(AltState.Running)&&alt.State==AltState.Error&&alt.ExitCode==8&&!alt.Healthy(),"engine exit 8 invalidates running state");
                Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE",null);
                for(int cycle=0;cycle<2;cycle++){
                    states.Clear();
                    using var lease=new CancellationTokenSource(6000);
                    var run=lifecycle.TrialRun(alt,lease.Token);
                    await ExpectFault(lifecycle.TrialRun(alt,lease.Token),Fault.Busy);
                    while(!run.IsCompleted&&lifecycle.Stage!=Stage.Checking)await Task.Delay(35,lease.Token);
                    if(run.IsCompleted)await run;
                    await ExpectFault(lifecycle.TrialRun(alt,lease.Token),Fault.Busy);
                    CheckLife(alt.Healthy()&&alt.State==AltState.Running&&states.Count(s=>s==AltState.AwaitingUac)==1,"one launch despite duplicate clicks, cycle "+cycle);
                    lease.Cancel();
                    try{await run;}catch(OperationCanceledException){}
                    CheckLife(!alt.Healthy()&&alt.State==AltState.Stopped&&states.Contains(AltState.Stopping)&&alt.ExitCode==0&&lifecycle.Stage==Stage.Idle,"stop and release, cycle "+cycle);
                }
            }finally{Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE",old);}
            CheckLife(KitSystem.Occupancy(1,[],false)==Fault.FilterProcess,"unowned engine");
            CheckLife(KitSystem.Occupancy(0,[("WinDivert","unknown","Running")],false)==Fault.OtherDriver,"foreign driver");
            CheckLife(KitSystem.Occupancy(0,[("WinDivert","unknown","Stopped")],false)==Fault.StaleDriver,"inactive registration");
            CheckLife(Flowseal.WorkerFailure(9)==Fault.Busy&&Flowseal.WorkerFailure(7)==Fault.Driver&&Flowseal.WorkerFailure(64+(int)Fault.Tunnel)==Fault.Tunnel,"worker exit diagnostics");
            string empty=Path.Combine(Path.GetTempPath(),"FlowDPI-Test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(empty);
            try{
                CheckLife(KitSystem.InactiveStage(empty),"empty GUID stage inert");
                var testLists=Directory.CreateDirectory(Path.Combine(empty,"lists")).FullName;
                var samplePath=Path.Combine(testLists,"list-google.txt");
                try{
                    using(var z=System.IO.Compression.ZipFile.OpenRead(alt.Archive!))
                    using(var src=z.GetEntry("zapret-discord-youtube-2.0.0/lists/list-google.txt")!.Open())
                    using(var dst=File.Create(samplePath))src.CopyTo(dst);
                    CheckLife(KitSystem.InactiveStage(empty,alt.Archive)&&File.Exists(samplePath),"verified historical files left intact");
                    using(var marker=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FlowDPI-"+Path.GetFileName(empty)["FlowDPI-Test-".Length..]+"-dirty"))
                        CheckLife(!KitSystem.InactiveStage(empty,alt.Archive),"live session marker blocks reuse");
                    File.AppendAllText(samplePath,"x");
                    CheckLife(!KitSystem.InactiveStage(empty,alt.Archive),"altered historic file blocks startup");
                }finally{File.Delete(samplePath);Directory.Delete(testLists);}
                File.WriteAllText(Path.Combine(empty,"sentinel"),"test");
                CheckLife(!KitSystem.InactiveStage(empty,alt.Archive)&&KitSystem.Occupancy(0,[],true)==Fault.OldStage,"unknown stage blocks startup");
            }finally{File.Delete(Path.Combine(empty,"sentinel"));Directory.Delete(empty);}
            return 0;
        }
        if(args.Contains("--provision")){
            string root=Directory.CreateTempSubdirectory("FlowDPI-Import-").FullName;
            string sibling=Path.Combine(root,Flowseal.PackageName);
            string installed=Path.Combine(root,"engines","Flowseal","2.0.0",Flowseal.PackageName);
            var freshInstall=new Flowseal();
            static void Expect(bool value,string label){
                if(!value)throw new Exception(label);
                Console.WriteLine("PASS "+label);
            }
            try{
                Expect(!freshInstall.Discover(sibling,installed)&&freshInstall.PackageFault==Fault.Missing,"empty installation");
                File.Copy(Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP")!,sibling);
                freshInstall.Import(sibling,installed);
                File.Delete(sibling);
                var reopened=new Flowseal();
                Expect(reopened.Discover(sibling,installed)&&reopened.Archive==installed,"restart without source ZIP");
                var info=Flowseal.Request(reopened.Archive!,Guid.NewGuid().ToString("N"),true);
                Expect(info.ArgumentList[1]==installed&&info.Verb=="runas","explicit worker receives managed ZIP, no launch");
                await reopened.Cleanup();
                Expect(reopened.Discover(sibling,installed),"shutdown retains package");
                File.WriteAllText(sibling,"not an archive");
                try{reopened.Import(sibling,installed);throw new Exception("accepted tampered ZIP");}
                catch(EngineException e) when(e.Kind==Fault.Integrity){}
                Expect(reopened.Discover(sibling,installed)&&reopened.Archive==installed,"bad import and bad sibling cannot displace valid copy");
                File.Delete(sibling);
                using(var damaged=File.OpenWrite(installed))damaged.WriteByte(0);
                Expect(!reopened.Discover(sibling,installed)&&reopened.PackageFault==Fault.Integrity&&reopened.Archive==null,"modified package fails closed");
                File.Copy(Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP")!,sibling);
                Expect(reopened.Discover(sibling,installed)&&KitWorker.Verify(installed)==41,"repair using verified sibling");
                File.Delete(installed);
                Expect(reopened.Discover(sibling,installed)&&reopened.Archive==installed,"fresh portable sibling import");
                File.Delete(sibling);
                File.Delete(installed);
                Expect(!reopened.Discover(sibling,installed)&&reopened.Archive==null,"removed package invalidates session");
                Expect(!Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Any(),"no staging leftovers");
                return 0;
            }finally{Directory.Delete(root,true);}
        }
        if(args.Contains("--stability")){
            var stabilityDb=Path.Combine(Path.GetTempPath(),"FlowDPI-"+Guid.NewGuid().ToString("N")+".db");
            try{
                var db=new Store(stabilityDb);var prefs=db.Load();
                db.Save(prefs);
                var modified=File.GetLastWriteTimeUtc(stabilityDb);
                using(var guard=File.Open(stabilityDb,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    for(int i=0;i<100;i++)db.Save(prefs);
                }
                if(File.GetLastWriteTimeUtc(stabilityDb)!=modified)throw new IOException();
                Console.WriteLine("PASS 100 unchanged SQLite saves skipped");
                prefs.Language="ru";db.Save(prefs);
                if(new Store(stabilityDb).Load().Language!="ru")throw new IOException();
                Console.WriteLine("PASS changed settings persisted across reopen");
                var watch=new Core(prefs,new ByeDpi(),_=>throw new Exception("unexpected traffic"),()=>throw new Exception("unexpected write"),(_,_)=>{});
                watch.NetworkTransition(true);
                using var stop=new CancellationTokenSource(50);
                try{await watch.WaitForNetwork(stop.Token);throw new Exception("stop ignored");}catch(OperationCanceledException){}
                Console.WriteLine("PASS resume wait cancellable");
                for(int i=0;i<30;i++)watch.NetworkTransition();
                var clock=Stopwatch.StartNew();
                if(!await watch.WaitForNetwork(default)||clock.ElapsedMilliseconds<4000||watch.Alive||prefs.Log.Count!=0)throw new Exception("unstable transition");
                Console.WriteLine("PASS 30 notifications coalesced, resume cooldown retained");
                using var pendingRead=new CancellationTokenSource(500);
                watch.NetworkTransition();
                try{await watch.SmartMeasure(pendingRead.Token);throw new Exception("read during transition");}catch(OperationCanceledException){}
                Console.WriteLine("PASS interrupted probe does not write");
            }finally{File.Delete(stabilityDb);}
            return 0;
        }
        if(args is ["--test","--profile-copy",var sourceDb,var copyDb]){
            var before=SHA256.HashData(File.ReadAllBytes(sourceDb));
            File.Copy(sourceDb,copyDb,false);
            var store=new Store(copyDb);
            var profile=store.Load();
            var original=JsonSerializer.Serialize(profile);
            store.Save(profile);
            if(original!=JsonSerializer.Serialize(new Store(copyDb).Load())||
               !before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(sourceDb))))return 31;
            Console.WriteLine("PASS previous SQLite copy, reload and original digest");
            return 0;
        }
        if(args.Contains("--official-version")){
            var release=await Shell.Lookup(default);
            if(release.verified!=null||UpdateManifest.Pins().Length!=0)throw new Exception();
            Console.WriteLine($"PASS GitHub read only: running {UpdateManifest.Display}, latest {release.version}, changelog characters {release.notes.Length}, no automatic installation");
            return 0;
        }
        if(args.Contains("--updates")){
            using var rsa=RSA.Create(3072);
            var testPin=Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
            var v=new Version(1,2,0);
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new{schema=1,channel="stable",platform="win-x64",version="1.2.0",installer="FlowDPI-1.2.0-x64.exe",sha256=new string('a',64)});
            var sig=rsa.SignData(bytes,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
            var package=UpdateManifest.Verify(bytes,sig,testPin,v);
            if(!package.Asset.AbsolutePath.EndsWith("/v1.2.0/FlowDPI-1.2.0-x64.exe"))return 30;
            Console.WriteLine("PASS signed manifest fixture");
            void Reject(Version ver){
                try{UpdateManifest.Verify(bytes,sig,testPin,ver);throw new Exception("accepted invalid manifest");}
                catch(InvalidDataException){}
            }
            Reject(UpdateManifest.Current);Reject(new Version(1,0,1));
            sig[0]^=1;Reject(v);sig[0]^=1;
            bytes[0]^=1;Reject(v);
            Console.WriteLine("PASS replay, substitution, invalid signature and modified data rejected");
            bytes[0]^=1;
            var ambiguous=System.Text.Encoding.UTF8.GetBytes("{\"channel\":\"test\","+System.Text.Encoding.UTF8.GetString(bytes)[1..]);
            try{
                UpdateManifest.Verify(ambiguous,rsa.SignData(ambiguous,HashAlgorithmName.SHA256,RSASignaturePadding.Pss),testPin,v);
                throw new Exception("duplicate field accepted");
            }catch(JsonException){}
            Console.WriteLine("PASS signed duplicate field rejected");
            string target=Path.GetTempFileName();
            try{
                byte[] Offer(int days)=>JsonSerializer.SerializeToUtf8Bytes(new{schema=1,channel="stable",platform="win-x64",version="1.2.0",
                    installer="FlowDPI-1.2.0-x64.exe",sha256=Convert.ToHexStringLower(SHA256.HashData(bytes)),changelog="signed notes",expiresUtc=DateTimeOffset.UtcNow.AddDays(days)});
                UpdateManifest.Offer CheckOffer(byte[] b,string[] pins)=>UpdateManifest.Authenticate(b,rsa.SignData(b,HashAlgorithmName.SHA256,RSASignaturePadding.Pss),pins,v);
                using var old=RSA.Create(3072);
                var other=Convert.ToBase64String(old.ExportSubjectPublicKeyInfo());
                var offer=CheckOffer(Offer(1),[other,testPin]);
                if(offer.Notes!="signed notes"||UpdateManifest.Newer(new(1,0,0)))throw new Exception();
                foreach(var mode in new[]{"expired","missing","revoked"}){
                    try{CheckOffer(Offer(mode=="expired"?-1:1),mode=="missing"?[]:mode=="revoked"?[other]:[testPin]);throw new Exception();}
                    catch(InvalidDataException){}
                    Console.WriteLine("PASS reject "+mode);
                }
                Console.WriteLine("PASS rotation and signed notes");
                if(UpdateManifest.AboveInstalled(v,"1.2.0.65535")||UpdateManifest.AboveInstalled(v,"1.3.0.1")||
                    UpdateManifest.AboveInstalled(v,"corrupt")||!UpdateManifest.AboveInstalled(v,"1.1.0.1"))return 77;
                Console.WriteLine("PASS installed version floor");
                var stage=target+".stage";
                foreach(var mode in new[]{"truncated","hash","cancel","success"}){
                    try{
                        await UpdateManifest.Stage(new MemoryStream(bytes),bytes.Length+(mode=="truncated"?1:0),stage,
                            mode=="hash"?"bad":offer.Hash,new Progress<int>(),new CancellationToken(mode=="cancel"));
                        if(mode!="success"||!File.ReadAllBytes(stage).SequenceEqual(bytes))throw new Exception();
                        File.Delete(stage);
                    }catch(InvalidDataException) when(mode is "truncated" or "hash"){}
                    catch(OperationCanceledException) when(mode=="cancel"){}
                    if(File.Exists(stage)||Directory.EnumerateFiles(Path.GetDirectoryName(target)!,Path.GetFileName(stage)+".*.part").Any())throw new Exception();
                    Console.WriteLine("PASS stage "+mode);
                }
                File.WriteAllText(target,"prior");
                var goodDigest="sha256:"+Convert.ToHexStringLower(SHA256.HashData(bytes));
                try{await UpdateManifest.SaveVerified(target,bytes,goodDigest);return 32;}
                catch(IOException){}
                try{await UpdateManifest.SaveVerified(target,bytes,"bad");return 33;}
                catch(InvalidDataException){}
                if(File.ReadAllText(target)!="prior"||Directory.EnumerateFiles(Path.GetDirectoryName(target)!,Path.GetFileName(target)+".*.part").Any())return 34;
                Console.WriteLine("PASS failed download commit preserves old file and removes partial");
            }finally{File.Delete(target);}
            return 0;
        }
        if(args.Contains("--smart")){SmartTests();return 0;}
        if(args.Contains("--yt-profile")){
            var archive=Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP")!;
            if(KitWorker.Verify(archive)!=41||!KitWorker.Isolated(archive))return 9;
            Console.WriteLine("PASS "+KitWorker.Label+" / official rule / one delta / general rollback");
            return 0;
        }
        if(args.Contains("--yt-local")){
            bool Reply(string value,bool ws)=>KitConsole.DiscordReply(JsonSerializer.Deserialize<JsonElement>(value),ws);
            if(!Reply("""{"url":"wss://gateway.discord.gg"}""",false)||Reply("""{"url":"wss://gateway.discord.gg.invalid"}""",false)||
               !Reply("""{"op":10,"d":{"heartbeat_interval":41250}}""",true)||Reply("""{"op":10}""",true))return 11;
            bool reached=false;
            using var transport=new SocketsHttpHandler{UseProxy=false,ConnectCallback=(ctx,ct)=>{
                reached=true;throw new IOException("fixture");
            }};
            using var invoker=new HttpMessageInvoker(transport,false);
            using var client=new System.Net.WebSockets.ClientWebSocket();
            client.Options.Proxy=null;
            try{await client.ConnectAsync(new Uri("ws://127.0.0.1/"),invoker,CancellationToken.None);}
            catch(Exception e){if(!reached){Console.WriteLine(e.Message);return 16;}}
            if(!reached)return 17;
            var sid=Guid.NewGuid().ToString("N");
            var driver=Path.Combine(KitSystem.Root,"FlowDPI-Test-"+sid,"bin","WinDivert64.sys");
            using var signal=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FlowDPI-"+sid+"-ready");
            if(KitConsole.Ready(driver))return 13;
            signal.Set();
            if(!KitConsole.Ready(driver))return 14;
            signal.Reset();
            if(KitConsole.Ready(driver))return 15;
            Console.WriteLine("PASS ready gate before startup / running / stopped");
            var aborted=new YouTubeTrace(new CancellationToken(true));
            await aborted.LocalTest(false);
            if(aborted.SessionValid||aborted.Failure!="Cancelled"||aborted.EndedUtc<aborted.StartedUtc)return 12;
            Console.WriteLine("PASS Discord API / Hello / aborted session");
            var addresses=Enumerable.Range(1,8).Select(i=>System.Net.IPAddress.Parse("192.0.2."+i)).ToArray();
            if(!YouTubeTrace.Candidates(addresses.Append(addresses[0]).Append(System.Net.IPAddress.IPv6Loopback)).SequenceEqual(addresses))return 8;
            int polls=0;
            if(!KitConsole.WaitClean(()=>++polls==3,4,1)||polls!=3||KitConsole.WaitClean(()=>false,3,1))return 7;
            Console.WriteLine("PASS 8 IPv4, duplicates, IPv6, delayed shutdown and persistent conflict");
            foreach(bool alert in new[]{false,true}){
                var trace=new YouTubeTrace();
                await trace.LocalTest(alert);
                Console.WriteLine(JsonSerializer.Serialize(trace));
                if(!trace.ClientHelloWritten||trace.Step!="TLS"||trace.Protocol!=null||trace.HttpStatus!=null||
                   trace.Failure==null||!trace.Milliseconds.ContainsKey("TCP")||
                   (alert?(trace.FirstRecordType!=21||trace.HandshakeReadBytes!=7):(trace.Failure!="Timeout"||trace.HandshakeReadBytes!=0)))return 9;
            }
            return 0;
        }
#endif
        if(args.Contains("--trial-stub")){
            var prefix=@"Local\FlowDPI-"+args.Last()+"-";
            using var stop=EventWaitHandle.OpenExisting(prefix+"stop");
            using var ready=EventWaitHandle.OpenExisting(prefix+"ready");
            using var dirty=EventWaitHandle.OpenExisting(prefix+"dirty");
            if(Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE")=="early")return 1;
            dirty.Set();
            if(Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE")=="dirty")return 1;
            ready.Set();
            if(Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE")=="crash"){
                await Task.Delay(800);ready.Reset();dirty.Reset();return 8;
            }
            if(!stop.WaitOne(Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE")=="long"?30000:9000))return 2;
            dirty.Reset();return 0;
        }
        if(args.Contains("--sleep")){await Task.Delay(15000);return 0;}
        if(args.Contains("--job")){
            if(!Engine.OwnJob())return 9;
            using var grandchild=Child("--sleep");
            Console.WriteLine(grandchild.Id);Console.Out.Flush();
            await Task.Delay(15000);return 0;
        }
        var log = new List<string>();
        void Assert(bool b, string test) { if (!b) throw new Exception(test); log.Add("PASS " + test); }
        Assert(BrowserRoute.Page(true).Contains("Тест видео")&&BrowserRoute.Page(false).Contains("Test YouTube"),"localized Edge landing");
        var good = new Sample(true, true, true, true, true, true, 50,Ws:true,TubeDns:true,CdnDns:true);
        var bad = good with { Gateway = false };
        Assert(Applications.Identify(Environment.ProcessPath!)==null,"unsupported executable excluded");
        Assert(!Applications.Valid([new(BrowserId.Edge,RoutingMode.Enabled),new(BrowserId.Edge,RoutingMode.Disabled)])&&!Applications.Valid([new((BrowserId)15,RoutingMode.Enabled)]),"reject duplicate and unknown clients");
        var prior=new Memory();
        var key=new Plan(ByeDpi.Id,"standard",3);
        string network="ABCDEF1122334455";
        var reading=new Reading(DateTime.UtcNow,network,Guid.NewGuid(),0,Target.Discord,"baseline",true,true,true,200,false,Failure.None,49,null,0.2);
        Assert(reading.Valid()&&reading.Ok&&!(reading with{Tcp=false}).Valid()&&!(reading with{Http=503}).Valid(),"consistent evidence stages");
        Assert(Validation.Classify(401)==Failure.Auth&&Validation.Classify(403)==Failure.Denied&&Validation.Classify(429)==Failure.RateLimit&&Validation.Classify(500)==Failure.Server,"response classifications");
        Assert(Validation.Support(2,2)>Validation.Support(2,1)&&Validation.Support(2,2)<Validation.Support(3,3),"sample support and agreement");
        var exported=System.Text.Encoding.UTF8.GetString(Validation.Export([reading]));
        Assert(!exported.Contains(network)&&!exported.Contains(reading.Run.ToString())&&!exported.Contains("Network")&&!exported.Contains("At\"")&&exported.Contains("DpiVerified\": false"),"report strips identities and timestamps");
        var entry=new Observation(network,Mode.Direct,3,true,20,false,DateTime.UtcNow,ByeDpi.Id,"standard",true,200,Outcome.AlreadyDirect,20);
        Assert(Benchmark.Weights.Sum()==100&&Benchmark.Weights.All(x=>x>=0),"normalized benchmark weights");
        Assert(Enumerable.Range(0,3).All(i=>Enumerable.Range(1,3).Select(r=>Benchmark.Order(r)[i]).Distinct().Count()==3),"balanced route positions");
        var data=(from round in Enumerable.Range(1,3)
                  from profile in new[]{"baseline","standard","compact8"}
                  from dest in Benchmark.Targets(BenchSet.All)
                  select reading with{Round=round,Profile=profile,Destination=dest,Source=Origin.Benchmark,
                      Ms=profile=="compact8"?10:3000,RouteVerified=profile=="baseline"?null:true}).ToArray();
        Assert(Benchmark.Assess(data,"standard",BenchSet.All)==Outcome.AlreadyDirect,"reachable baseline yields no gain");
        Assert(Benchmark.Assess(data[..^1],"standard",BenchSet.All)==Outcome.Inconclusive,"incomplete comparison");
        var dropped=data.Select(x=>x.Profile=="baseline"&&x.Destination==Target.Discord?x with{Http=null,Error=Failure.Tls,Tls=false}:x).ToArray();
        Assert(Benchmark.Assess(dropped,"standard",BenchSet.All)==Outcome.Improved,"repeated transport difference");
        foreach(var error in new[]{Failure.Auth,Failure.Dns,Failure.Server}){
            var unavailable=data.Select(x=>x.Profile=="baseline"&&x.Destination==Target.Discord?x with{Http=null,Error=error}:x).ToArray();
            Assert(Benchmark.Assess(unavailable,"standard",BenchSet.All)==Outcome.Inconclusive,"exclude "+error);
        }
        Assert(!(data[3] with{RouteVerified=false}).Ok,"reject direct fallback");
        var outage=data.Select(x=>x.Destination==Target.YouTube?x with{Http=503,Error=Failure.Server}:x).ToArray();
        Assert(Benchmark.Assess(outage,"standard",BenchSet.All)==Outcome.Inconclusive,"shared remote outage");
        var small=Metrics.From(data.Where(x=>x.Profile=="compact8"));
        Assert(small is {Count:9,Median:10,P95:null,Changes:0}&&small.Interval.Low is >.70 and <.71,"small sample Wilson interval and p95 guard");
        var large=Metrics.From(Enumerable.Range(1,20).Select(ms=>reading with{Ms=ms}));
        Assert(large.Median==10.5&&large.P95==19,"nearest rank p95");
        Assert(Benchmark.Rating(small,0,0,0)==50&&Benchmark.Rating(small,1,1,1)<Benchmark.Rating(small,1,0,0),"confidence and cost");
        Assert(prior.History(network,key).Score==50,"missing benchmark stays neutral");
        Assert(BrowserRoute.Page(true).Contains("Контрольный")&&!BrowserRoute.Page(false).Contains("Контрольный"),"route language isolation");
        var selection=new Memory();
        var candidate=new Fake{Capabilities=new(ByeDpi.Id,3,["standard","compact8"],false,true)};
        var ranking=new Core(selection,candidate,_=>Task.FromResult(good),()=>{},(_,_)=>{}){Id=network};
        selection.Log.Add(entry with{Trial=false,Result=Outcome.Unpaired});
        void AddTrial(Guid session){
            selection.Readings.AddRange(data.Select(x=>x with{Run=session}));
            selection.Log.Add(entry with{Session=session,Paired=true});
            selection.Log.Add(entry with{Session=session,Profile="compact8",Result=Outcome.Improved,Paired=true});
        }
        AddTrial(Guid.NewGuid());
        Assert(ranking.Preferred(ByeDpi.Id)?.Profile=="standard","one comparative gain cannot replace known good");
        AddTrial(Guid.NewGuid());
        Assert(ranking.Preferred(ByeDpi.Id)?.Profile=="standard","small latency difference cannot force a switch");
        selection.Readings=selection.Readings.Select(x=>x.Profile=="standard"&&x.Round==1?x with{Http=null,Error=Failure.Proxy,Timeout=true}:x).ToList();
        Assert(ranking.Preferred(ByeDpi.Id)?.Profile=="compact8","repeated gains with reliability margin");
        Assert(LinkCheck.Tunnel(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"Wintun Tunnel")&&
            !LinkCheck.Tunnel(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"Realtek"),"tunnel adapter detection");
        Assert(LinkCheck.PathFor(null)==SocketPath.Unknown&&LinkCheck.PathFor(System.Net.IPAddress.Loopback)==SocketPath.Loopback,"local and ambiguous paths never prove egress");
        Assert(reading.TunnelStatus==TunnelState.Unknown&&!(reading with{Outbound=(SocketPath)99}).Valid(),"legacy and invalid path classification");
        var late=dropped.Select(x=>x.Error==Failure.Tls?x with{Timeout=true}:x).ToArray();
        Assert(Benchmark.Assess(late,"standard",BenchSet.All)==Outcome.Improved,"repeated TLS deadlines with confirmed TCP and matched successful profile");
        Assert(Benchmark.Assess(late.Select(x=>x.Timeout?x with{Tcp=false}:x).ToArray(),"standard",BenchSet.All)==Outcome.Inconclusive,"unconfirmed TCP cannot establish TLS gain");
        var bm=new Memory();
        var be=new Fake{Capabilities=new ByeDpi().Capabilities};
        var bc=new Core(bm,be,_=>Task.FromResult(good),()=>{},(_,_)=>{}){Id=bm.Network()};
        Assert(bc.Ranked(ByeDpi.Id).Select(x=>x.Profile).SequenceEqual(["standard","compact8"]),"native selection excludes browser-only plans");
        int attempts=0;
        bool passedBrowser=await bc.StartBrowser(BrowserId.Chrome,(direct,t)=>Task.FromResult(!direct&&
            (bc.Current.Profile=="record-sni"&&++attempts==1||bc.Current.Profile=="record-first")),default);
        Assert(passedBrowser&&bc.Current.Profile=="record-first"&&bc.VerifiedBrowser==BrowserId.Chrome&&bm.Log.Count(x=>x.Ok)==1,"one browser success insufficient, fallback confirmed twice");
        await bc.Stop();
        Assert(!bc.Alive&&bc.VerifiedBrowser==null&&bc.BrowserPlans(BrowserId.Chrome).First().Profile=="record-first"&&
            bc.BrowserPlans(BrowserId.Edge).Skip(1).First().Profile=="record-sni","browser winner scoped and stopped");
        Assert(!await bc.StartBrowser(BrowserId.Chrome,(_,_)=>Task.FromResult(false),default)&&!bc.Alive&&bm.Log.Count(x=>x.Ok)==1,"browser failure keeps prior verified history, no false promotion");
        var startup=new Memory{UseProxy=true,PowerBrowser=BrowserId.Chrome};
        Assert(startup.LaunchTarget==null,"disabled browser cannot auto-launch");
        Applications.Set(startup,BrowserId.Chrome,RoutingMode.Enabled);
        Assert(startup.LaunchTarget==BrowserId.Chrome,"opt-in power button");
        startup.UseProxy=false;
        Assert(startup.LaunchTarget==null,"diagnostics never launch a browser");
        Applications.Set(startup,BrowserId.Chrome,RoutingMode.Removed);
        Assert(startup.PowerBrowser==null,"removal clears power preference");
        bm.Log.Add(entry with{Id=bc.Id,Adapter="player.Chrome",Profile="record-sni",Ok=true,Trial=true});
        Assert(bc.BrowserPlans(BrowserId.Chrome).First().Profile=="record-sni"&&bc.BrowserPlans(BrowserId.Edge).First().Profile=="standard","sustained playback scoped by browser");
        bool restored=await bc.StartBrowser(BrowserId.Chrome,(direct,t)=>Task.FromResult(!direct&&bc.Current.Profile=="record-first"),default);
        Assert(restored&&bc.RolledBack&&bc.Selected==Choice.Rollback&&bc.Current.Profile=="record-first","failed media preference falls back only after verification");
        int countBefore=bm.Log.Count;
        bc.RecordPlayback(BrowserId.Edge,true);
        Assert(bm.Log.Count==countBefore,"ignore playback from wrong browser");
        bc.RecordPlayback(BrowserId.Chrome,true);
        Assert(bm.Log.Last().Adapter=="player.Chrome"&&bm.Log.Last().Ok,"owned playback history separate from native samples");
        await bc.Stop();
        bc.RecordPlayback(BrowserId.Chrome,false);
        Assert(bm.Log.Count==countBefore+1,"ignore playback after stop");
        Assert(BrowserRoute.Page(true).Contains("Буферизация")&&BrowserRoute.Page(false).Contains("seconds>=60&&loaded&&wall-started>=60000"),"buffer and elapsed media time required");
        Assert(BrowserRoute.ParseServices("maskf")==15&&BrowserRoute.ParseServices("mask3")==3&&BrowserRoute.ParseServices("mask0")==0,"distinguish full, partial and failed browser probes");
        Assert(BrowserRoute.ParseServices("maskff")==null&&BrowserRoute.ParseServices("maskx")==null&&BrowserRoute.ParseServices("passed")==null,"reject malformed browser reports");
        var fsTrial=new Flowseal();
        var fsRegistry=new Adapters([fsTrial]);
        Assert(fsTrial.Capabilities.ExplicitOnly&&fsTrial.Capabilities.RequiresDriver&&!fsRegistry.Candidates(3).Any(),"Flowseal never auto-selected");
        Assert(!fsRegistry.Candidates(3,"flowseal").Any()&&!fsTrial.Diagnostics().DriverReady,"trial not ready on registration");
        Assert(fsTrial.Validate(Flowseal.Trial)==Fault.None&&fsTrial.Validate(Flowseal.Trial with{Profile="other"})==Fault.Unsupported,"fixed trial configuration");
        try{await fsRegistry.Start(Flowseal.Trial,default);throw new Exception("unexpected start");}
        catch(EngineException ex){Assert(ex.Kind==Fault.Missing&&fsRegistry.Stage==Stage.Idle,"no implicit worker launch");}
        try{await fsTrial.Prepare(new CancellationToken(true));throw new Exception("unexpected prepare");}
        catch(OperationCanceledException){Assert(!fsTrial.Healthy(),"cancel before preparation");}
        var trialRequest=Flowseal.Request(@"C:\Test folder\sample.zip",Guid.NewGuid().ToString("N"));
#if NATIVE_KIT
        Assert(trialRequest.Verb=="runas"&&trialRequest.FileName==Environment.ProcessPath&&trialRequest.ArgumentList[1]==@"C:\Test folder\sample.zip"&&trialRequest.ArgumentList.Count==4,"manual native worker request");
#else
        Assert(trialRequest.Verb=="runas"&&trialRequest.ArgumentList[5]==@"C:\Test folder\sample.zip"&&trialRequest.ArgumentList.Count==10,"single UAC launch spec without policy override");
#endif
        if(Flowseal.Installed){
            string badZip=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".zip");
            File.WriteAllText(badZip,"invalid");
            try{fsTrial.Configure(badZip);throw new Exception("unverified archive accepted");}
            catch(EngineException ex){Assert(ex.Kind==Fault.Integrity&&fsTrial.Archive==null,"reject modified package");}
            finally{File.Delete(badZip);}
        }
        await fsTrial.Stop();await fsTrial.Cleanup();await fsTrial.Cleanup();
        Assert(!fsTrial.Blocked&&fsRegistry.Current==Plan.Direct,"idempotent trial cleanup");
        if(Flowseal.Installed&&Environment.GetEnvironmentVariable("FLOWDPI_TEST_ZIP") is {} fixture){
            fsTrial.Configure(fixture);
#if NATIVE_KIT
            Assert(KitWorker.Verify(fixture)==41,"native pinned profile and payload");
            Assert(KitConsole.SelfCheck(),"kit safeguards");
            Assert(KitSystem.Media(71)=="Wi-Fi","IEEE 802.11 supported");
            Assert(KitSystem.Media(6)=="Ethernet","Ethernet still supported");
            Assert(KitSystem.Media(131)==null&&KitSystem.Media(24)==null&&KitSystem.Media(23)==null,"reject tunnel, loopback and PPP");
            if(Environment.GetEnvironmentVariable("FLOWDPI_KIT_LOCAL")=="1"){
                Console.WriteLine($"Defender={KitSystem.Defender()} physical={KitSystem.Physical(out _)} drivers={KitSystem.Drivers().Length} config={KitSystem.Fingerprint().Length} sockets={KitSystem.Sockets()!=null}");
                var sys=Environment.GetEnvironmentVariable("FLOWDPI_KIT_SYS");
                if(sys!=null)Assert(BrowserRoute.Trusted(sys),"signed driver trust offline");
            }
#endif
            using var abortTrial=new CancellationTokenSource(12000);
            bool signaled=false;
            var trialCore=new Core(new Memory(),[fsTrial],_=>throw new Exception("unexpected probe"),
                ()=>throw new Exception("unexpected save"),(phase,_)=>signaled=phase==Phase.Test);
            var activeTrial=trialCore.TrialRun(fsTrial,abortTrial.Token);
            try{
                while(!activeTrial.IsCompleted&&trialCore.Stage!=Stage.Checking)await Task.Delay(40,abortTrial.Token);
                Assert(fsTrial.Healthy()&&!fsRegistry.Candidates(3).Any()&&!trialCore.Alive,"ready trial does not confirm service or auto-select");
                if(args.Contains("--integration")){
                    using var localTrial=new BrowserRoute(BrowserId.Chrome);
                    if(localTrial.Installed){
                        using var browserEnd=new CancellationTokenSource(5000);
                        var localRun=localTrial.Run(new ByeDpi(),false,browserEnd.Token,trial:fsTrial);
                        while(!localRun.IsCompleted&&localTrial.Proof==RouteProof.Checking)await Task.Delay(80);
                        bool clean=localTrial.Proof==RouteProof.Direct&&localTrial.Video==Playback.Untested&&localTrial.OwnedRequests==0;
                        browserEnd.Cancel();await localRun;
                        Assert(clean&&!localTrial.Running,"Flowseal browser direct local callback without proxy or external playback");
                    }
                }
            }finally{
                abortTrial.Cancel();
                try{await activeTrial;}catch(OperationCanceledException){}
            }
            Assert(signaled&&!fsTrial.Healthy()&&!fsTrial.Blocked&&trialCore.Stage==Stage.Idle&&trialCore.Current==Plan.Direct,"simulated worker readiness and rollback without UAC");
            var previousFailure=Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE");
            try{
                foreach(var failure in new[]{"early","early","dirty"}){
                    Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE",failure);
                    using var failureLimit=new CancellationTokenSource(6000);
                    try{await trialCore.TrialRun(fsTrial,failureLimit.Token);throw new Exception("failed stub accepted");}
                    catch(EngineException ex){
                        bool dirtyFailure=failure=="dirty";
                        Assert(ex.Kind==(dirtyFailure?Fault.Cleanup:Fault.Worker)&&fsTrial.Blocked==dirtyFailure&&!fsTrial.Healthy(),
                            "startup failure "+failure+" and cleanup lockout");
                    }
                }
            }finally{Environment.SetEnvironmentVariable("FLOWDPI_STUB_FAILURE",previousFailure);}
        }
        Assert(!BrowserRoute.Page(false,true).Contains("via SOCKS5")&&BrowserRoute.Page(true,true).Contains("без SOCKS5"),"trial playback page does not claim proxy routing");
        var sockets=new DiscordEvidence().Add(SocketPath.Tunnel).Add(SocketPath.Other).Add(SocketPath.Unknown).Add(SocketPath.Loopback);
        Assert(sockets==new DiscordEvidence(1,1,1,0),"Discord mixed paths never count as voice");
        #if YT_ALT12
        const string expectedProfile="general-yt-alt12";
#else
        const string expectedProfile="general";
#endif
        Assert(Flowseal.Trial.Profile==expectedProfile&&fsTrial.Validate(Flowseal.Trial with{Profile="general-tls"})==Fault.Unsupported,"do not reuse partial evidence");
        Assert(BrowserRoute.Page(true).Contains("60 секунд")&&BrowserRoute.Page(false).Contains("getPlaybackRate()!==1"),"60 seconds at normal rate");
        try{DiscordTrial.Launch(fsTrial);throw new Exception("trial guard");}
        catch(EngineException ex){Assert(ex.Kind==Fault.DriverMissing,"desktop requires active trial");}
        if(args.Contains("--focused")){Console.WriteLine("Focused "+log.Count);return 0;}
        ranking.Id="EEEEEEEEEEEEEEEE";
        Assert(ranking.Preferred(ByeDpi.Id)?.Profile=="standard","network evidence isolated");
        var mem = new Memory();
        var fake = new Fake();
        Queue<Sample> q = [];
        string id = "1234567890123456";
        var core = new Core(mem, fake, t => { t.ThrowIfCancellationRequested(); return Task.FromResult(q.Dequeue()); }, () => { }, (_, _) => { }) { Id = id };
        q.Enqueue(good);
        Assert(await core.Cycle(false, default) && !fake.Alive, "direct");
        Assert(core.Verified==Phase.Direct,"direct access never maps to Connected");
        Assert(!(good with{OEmbed=false}).Good,"metadata failure affects service");
        Assert(!(good with{Ws=false}).Good,"WebSocket failure affects service");
        Assert(!(good with{TubeDns=false}).Good,"YouTube DNS failure affects service");
        q = new([bad, bad, bad, good, good]);
        var reverse=new Plan("test","Reverse",1);
        Assert(await core.Cycle(false, default) && core.Current == reverse && fake.Alive, "fallback and verify twice");
        Assert(core.Verified==Phase.Online && core.Snapshot==reverse,"verified snapshot");
        fake.Alive=false;Assert(core.Verified==Phase.Error,"lost engine cannot report Connected");fake.Alive=true;
        Assert(mem.History(id,reverse).Score > mem.History(id,new("test","Split",1)).Score, "reliability");
        q = new([bad, bad, bad, bad, good, good]);
        Assert(await core.Cycle(true, default) && core.Current == reverse && fake.Started.Count == 4, "rollback");
        fake.Reject=Mode.Split;
        q=new([bad,bad,bad,good,good]);
        Assert(await core.Cycle(true,default)&&core.Current==reverse&&q.Count==0,"restore snapshot on incompatible alternative");
        fake.Reject=Mode.Direct;
        await core.Stop(); await core.Stop();
        Assert(!fake.Alive, "idempotent shutdown");
        q = new([bad, bad, good, good]);
        Assert(await core.Cycle(false, default) && fake.Started.Last() == Mode.Reverse, "cached priority");
        await core.Stop();
        q = new([bad with { Internet = false }]);
        Assert(!await core.Cycle(false, default) && !fake.Alive, "offline");
        q = new([bad with { Outage = true }, bad with { Outage = true }]);
        Assert(!await core.Cycle(false, default) && !fake.Alive, "outage");
        q = new([bad, good]);
        Assert(await core.Cycle(true, default) && !fake.Alive, "transient failure");
        q = new([bad, good]);
        Assert(await core.Cycle(false, default) && !fake.Alive, "initial confirmation");
        q=new([bad,bad,bad,bad,bad]);
        Assert(!await core.Cycle(false,default)&&!fake.Alive&&q.Count==0,"bounded failure and direct fallback");
        fake.Fail = true; q = new([bad, bad]);
        try { await core.Cycle(false, default); throw new Exception(); } catch (IOException) { Assert(!fake.Alive, "start error cleanup"); }
        try { await core.Cycle(false, new CancellationToken(true)); throw new Exception(); } catch (OperationCanceledException) { Assert(!fake.Alive, "cancellation"); }
        try { Engine.Args(Mode.Split, 4); throw new Exception(); } catch (ArgumentException) { Assert(true, "mask validation"); }
        try { Engine.Args((Mode)99, 1); throw new Exception(); } catch (ArgumentException) { Assert(true, "mode validation"); }
        Assert(!Engine.Args(Mode.Reverse, 2).Contains("discord"), "independent service selection");
        string path = Path.GetTempFileName();
        try
        {
            mem.UseProxy=true;mem.ProxyHost="127.0.0.2";mem.ProxyPort=3456;
            Applications.Set(mem,BrowserId.Chrome,RoutingMode.Enabled);
            Applications.Set(mem,BrowserId.Edge,RoutingMode.Removed);
            var savedScope=selection.Scope;
            var benchStore=new Store(path);
            benchStore.Save(selection);
            Assert(benchStore.Load().History(network,new(ByeDpi.Id,"compact8",3)).Weight==.6&&benchStore.Load().Scope==savedScope,"paired sessions survive SQLite");
            mem.Readings.Add(reading);
            mem.Scope=BenchSet.YouTube;
            mem.PowerBrowser=BrowserId.Chrome;
            var db = new Store(path); db.Save(mem);
            Assert(db.Load().LaunchTarget==BrowserId.Chrome,"one-click choice survives SQLite round trip");
            Assert(db.Load().Readings.Single()==reading&&db.Load().Scope==BenchSet.YouTube,"evidence survives SQLite");
            mem.Readings.Clear();db.Save(mem);Assert(db.Load().Readings.Count==0,"evidence deletion");
            Assert(Applications.Mode(db.Load(),BrowserId.Chrome)==RoutingMode.Enabled&&Applications.Mode(db.Load(),BrowserId.Edge)==RoutingMode.Removed,"application profile persistence");
            Assert(db.Load() is {UseProxy:true,ProxyHost:"127.0.0.2",ProxyPort:3456},"SQLite endpoint round trip");
            mem.Log.Add(new(id,Mode.Direct,3,true,89,true,DateTime.UtcNow,ByeDpi.Id,"compact8",true,310));db.Save(mem);
            Assert(db.Load().Log.Last() is {Trial:true,DurationMs:310}&&db.Load().History(id,new(ByeDpi.Id,"compact8",3)).Weight==0,"legacy trials have no paired support");
            Assert(db.Load().Log.SequenceEqual(mem.Log), "SQLite round trip");
            mem.Log.Clear(); db.Save(mem); Assert(db.Load().Log.Count == 0, "profile deletion");
            mem.Language = "xx"; db.Save(mem);
            try { db.Load(); throw new Exception(); } catch (InvalidDataException) { Assert(true, "invalid settings"); }
        }
        finally { File.Delete(path); }
        var engine=new Engine();
        var zap=new Plan(engine.Capabilities.Id,"Split",1);
        try{await engine.Start(zap,new CancellationToken(true));throw new Exception();}
        catch(OperationCanceledException){Assert(!engine.Healthy(),"actual adapter pre-cancel");}
        await engine.Stop();await engine.Stop();Assert(!engine.Healthy(),"actual adapter empty shutdown");
        Assert(engine.Detect()==Fault.Quarantined&&engine.Validate(zap)==Fault.Quarantined,"quarantine gate");
        try{await engine.Start(zap,default);throw new Exception();}catch(EngineException e){Assert(e.Kind==Fault.Quarantined&&!engine.Healthy(),"blocked adapter start");}
        await AdapterTests(Assert,good,bad,id);
        Assert(Audit.Code(new IOException("private user data"))=="io","redact untrusted message");
        string asset="https://github.com/StepErrrr/FlowDPI/releases/download/v1.2.3/FlowDPI-1.2.3-x64.exe";
        string digest="sha256:"+new string('a',64);
        Assert(Audit.ValidRelease(asset,digest)&&!Audit.ValidRelease(asset+"?bad",digest)&&!Audit.ValidRelease(asset,"sha256:abc"),"update origin and digest format");
        var restricted=new Core(new Memory(),engine,_=>Task.FromResult(bad),()=>{},(_,_)=>{});
        Assert(!await restricted.Cycle(false,default)&&restricted.Verified==Phase.Limited,"diagnostic mode skips candidates");
        using var recoveryCancel=new CancellationTokenSource();
        var blocked=new TaskCompletionSource<Sample>(TaskCreationOptions.RunContinuationsAsynchronously);
        var recovery=new Core(new Memory(),fake,t=>blocked.Task.WaitAsync(t),()=>{},(_,_)=>{});
        var pending=recovery.Cycle(true,recoveryCancel.Token);
        try{await recovery.Cycle(true,default);throw new Exception();}
        catch(InvalidOperationException ex){Assert(ex.Message=="busy","no concurrent recovery");}
        recoveryCancel.Cancel();
        try{await pending;throw new Exception();}catch(OperationCanceledException){Assert(!fake.Alive,"in-flight recovery cancellation");}
        fake.Fail=false;
        q=new([bad,bad,good,good]);await core.Cycle(false,default);
        q=new([bad,bad,bad,bad,good,bad,bad]);
        Assert(!await core.Cycle(true,default)&&!fake.Alive&&core.Verified==Phase.Limited,"rollback second probe failed");
        var tmp=Directory.CreateTempSubdirectory("FlowTests");
        try{
            var adapter=new ByeDpi();
            Assert(!new Adapters([adapter]).Candidates(3).Any(),"explicit opt-in only");
            Assert(ByeDpi.VersionOk("17.3\r\n")&&!ByeDpi.VersionOk("17.30"),"exact engine version");
            Assert(!new ProxyEndpoint("0.0.0.0",1080).Valid&&!new ProxyEndpoint("192.168.1.1",1080).Valid&&!new ProxyEndpoint("127.0.0.1",80).Valid&&!new ProxyEndpoint("127.0.0.2",65536).Valid,"reject public and invalid endpoints");
            try{adapter.Configure(new("localhost",1080));throw new Exception();}
            catch(EngineException e){Assert(e.Kind==Fault.Arguments,"configuration fault");}
            try{await adapter.Initialize(new(ByeDpi.Id,"standard",3),new CancellationToken(true));throw new Exception();}
            catch(OperationCanceledException){Assert(adapter.Pid==null,"cancel before launch");}
            Assert(ByeDpi.Inspect(tmp.FullName)==Fault.Missing,"missing proxy");
            File.WriteAllBytes(Path.Combine(tmp.FullName,"ciadpi.exe"),new byte[104960]);
            Assert(ByeDpi.Inspect(tmp.FullName)==Fault.Integrity,"same size corrupt engine");
            Assert(Engine.Inspect(tmp.FullName)==Fault.Missing,"missing engine");
            File.WriteAllText(Path.Combine(tmp.FullName,"winws.exe"),"invalid");
            Assert(Engine.Inspect(tmp.FullName)==Fault.DriverMissing,"missing WinDivert");
            foreach(string name in new[]{"WinDivert.dll","WinDivert64.sys","cygwin1.dll"})File.WriteAllText(Path.Combine(tmp.FullName,name),"invalid");
            Assert(Engine.Inspect(tmp.FullName) is Fault.Permissions or Fault.Integrity,"reject untrusted directory");
            Assert(!Engine.Matches("WinDivert64.sys",new MemoryStream([0,1,2])),"reject altered driver");
        }finally{tmp.Delete(true);}
        if(args.Contains("--integration")){
            int before=log.Count;
            var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
            listener.Start();
            int port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            var probe=Transport.Test("127.0.0.1",port,default);
            using(var peer=await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5))){peer.Close();}
            listener.Stop();
            Assert(await probe==new Transport(true,false),"loopback TCP success TLS refusal");
            Assert(await Transport.Test("127.0.0.1",port,default)==new Transport(false,null),"closed port TLS skipped");
            using(var child=Child("--sleep")){
                Assert(!child.HasExited&&Engine.End(child)&&child.HasExited,"native process termination");
            }
            using(var broker=Child("--job")){
                string line=await broker.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5))??throw new Exception("job creation");
                using var descendant=Process.GetProcessById(int.Parse(line));
                Assert(!descendant.HasExited&&Engine.End(broker)&&descendant.WaitForExit(4000),"job cleanup after broker death");
            }
            Assert(Engine.Registered()!=null,"Windows service registration readable");
            using(var rejected=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--worker"){UseShellExecute=false,CreateNoWindow=true})!)
                Assert(rejected.WaitForExit(3000)&&rejected.ExitCode==(int)Fault.Quarantined,"worker entry denied");
            Assert(await Lab.Echo(),"UDP nonce roundtrip on loopback");
            await Lab.Start();
            try{
                if(args.Contains("--proxy"))await RealProxy(Assert,args.Contains("--playback"));
                var local=await Probes.Run(default);
                Console.WriteLine(local);
                Assert(local.Good&&local.Ws==true,"local HTTPS and WebSocket");
                Assert(await Lab.Tls(default)==new Transport(true,true),"local TCP TLS certificate pin");
                Lab.FailGateway=true;
                var isolated=new Memory();
                var watched=new Core(isolated,engine,Probes.Run,()=>throw new Exception("fixture persisted"),(_,_)=>{}){Id="0000000000000001"};
                watched.GuardNetwork(()=>true);
                Assert(await watched.SmartMeasure(default)==false&&watched.Last?.Mask==1,"repeated local gateway 503 isolated to Discord");
                var retry=new Core(new Memory(),engine,Probes.Run,()=>{},(_,_)=>{});
                bool reached=await retry.Cycle(false,default);
                Assert(!reached && retry.Last is { Gateway:false, Good:false, Internet:true } && retry.Verified==Phase.Limited,"HTTP 503 identified");
                var watch=Stopwatch.StartNew();
                Lab.FailGateway=false;
                Assert(await watched.SmartMeasure(default,RepairCause.Rollback)==true&&isolated.Log.Count==0,"rollback double check without test learning");
                Assert(await retry.Cycle(true,default)&&retry.Verified==Phase.Direct,"local direct recovery after 503");
                Console.WriteLine("local recovery ms="+watch.Elapsed.TotalMilliseconds);
                Console.WriteLine("local H3="+((await Transport.Quic(default))?.ToString()??"unavailable"));
            }finally{await Lab.Stop();}
            if(Array.IndexOf(args,"--verify") is int index&&index>=0){
                foreach(string name in new[]{"WinDivert.dll","WinDivert64.sys"}){
                    using var file=File.OpenRead(Path.Combine(args[index+1],name));
                    Assert(Engine.Matches(name,file),"official "+name+" digest");
                }
            }
            log.Add("INTEGRATION "+(log.Count-before));
        }
        Console.WriteLine(string.Join(Environment.NewLine, log));
        return 0;
    }
}
