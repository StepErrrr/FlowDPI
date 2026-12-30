namespace Flow;

enum Choice { Default, Known, Evidence, Alternative, Repair, Rollback }
enum RepairCause { None, ProcessLost, ServiceFailure, Rollback }
partial class Core
{
    public Choice Selected{get;private set;}
    public int Repairs{get;private set;}
    public bool RolledBack{get;private set;}
    public void ResetBudget(){Repairs=0;RolledBack=false;}

    public BrowserId? VerifiedBrowser{get;private set;}
    static bool BrowserProfile(Plan p)=>p.Adapter==ByeDpi.Id&&p.Profile is "record-sni" or "record-first";
    internal IEnumerable<Plan> BrowserPlans(BrowserId browser){
        var known=mem.Log.LastOrDefault(x=>x.Id==Id&&x.Adapter=="browser."+browser&&x.Profile!="baseline"&&x.Ok)?.Profile;
        var media=mem.Log.Where(x=>x.Id==Id&&x.Adapter=="player."+browser).Reverse().ToArray();
        int VideoRank(Plan plan){
            var recent=media.Where(x=>x.Profile==plan.Profile).Take(2).ToArray();
            if(recent.FirstOrDefault()?.Ok==true)return 1;
            return recent.Length==2&&recent.All(x=>!x.Ok)?-1:0;
        }
        return session.Candidates(3,ByeDpi.Id).Where(p=>BrowserProfile(p)||p.Profile=="standard")
            .OrderByDescending(VideoRank).ThenByDescending(p=>p.Profile==known).ThenByDescending(p=>p.Profile=="standard");
    }

    internal void RecordPlayback(BrowserId browser,bool sustained){
        if(VerifiedBrowser!=browser||!Alive||Id==""||mem.Network()!=Id)return;
        mem.Log.Add(new(Id,Mode.Direct,3,sustained,null,false,DateTime.UtcNow,"player."+browser,
            Current.Profile,Trial:true,Result:sustained?Outcome.Unpaired:Outcome.Failed));
        if(mem.Log.Count>400)mem.Log.RemoveAt(0);
        save();
    }

    // Browser results never promote a failing Schannel profile or count as proof of filtering.
    public async Task<bool> StartBrowser(BrowserId browser,Func<bool,CancellationToken,Task<bool>> check,CancellationToken cancel){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        try{
            if(Stage!=Stage.Idle||Id=="")throw new EngineException(Fault.Conflict);
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(TimeSpan.FromSeconds(180));
            var t=limit.Token;
            var run=Guid.NewGuid();
            bool directAllowed=LinkCheck.State()==TunnelState.NotDetected;
            bool? direct=null;
            async Task<bool> Twice(bool baseline){
                bool both=true;
                for(int n=0;n<2;n++){
                    t.ThrowIfCancellationRequested();
                    if(mem.Network()!=Id)throw new EngineException(Fault.Conflict);
                    bool pass=await check(baseline,t);
                    t.ThrowIfCancellationRequested();
                    if(mem.Network()!=Id)throw new EngineException(Fault.Conflict);
                    both&=pass;
                    if(!pass&&!baseline&&Current.Profile!="standard")break;
                }
                return both;
            }
            var previous=mem.Log.LastOrDefault(x=>x.Id==Id&&x.Adapter=="browser."+browser&&x.Profile!="baseline"&&x.Ok)?.Profile;
            bool failed=false;
            foreach(var plan in BrowserPlans(browser).ToArray()){
                report(Phase.Test,browser+" · "+plan.Profile);
                await session.Start(plan,t);
                if(directAllowed&&direct==null){
                    direct=await Twice(true);
                    mem.Log.Add(new(Id,Mode.Direct,3,direct.Value,null,false,DateTime.UtcNow,"browser."+browser,"baseline",
                        Trial:true,Result:Outcome.Unpaired,Session:run));
                    if(mem.Log.Count>400)mem.Log.RemoveAt(0);
                }
                bool ok=await Twice(false)&&session.Confirm();
                mem.Log.Add(new(Id,Mode.Direct,3,ok,null,false,DateTime.UtcNow,"browser."+browser,plan.Profile,
                    Trial:true,Result:ok?(direct==true?Outcome.AlreadyDirect:Outcome.Unpaired):Outcome.Failed,Session:run));
                if(mem.Log.Count>400)mem.Log.RemoveAt(0);
                save();
                if(ok){
                    VerifiedBrowser=browser;
                    RolledBack=failed&&previous==plan.Profile;
                    Selected=RolledBack?Choice.Rollback:previous==plan.Profile?Choice.Known:Choice.Evidence;
                    return true;
                }
                failed=true;
                await session.Stop();
            }
            return false;
        }catch(OperationCanceledException) when(!cancel.IsCancellationRequested){await session.Stop();throw new EngineException(Fault.Timeout);}
        catch{await session.Stop();throw;}
        finally{Volatile.Write(ref busy,0);}
    }

    internal IEnumerable<Plan> Ranked(string adapter)=>session.Candidates(3,adapter)
        .Where(p=>!BrowserProfile(p)).Distinct().OrderByDescending(p=>mem.History(Id,p).Score);

    internal Plan? Preferred(string adapter){
        var plans=Ranked(adapter).ToList();
        if(plans.Count==0)return null;
        var known=mem.Log.LastOrDefault(x=>x.Id==Id&&x.Ok&&!x.Trial&&plans.Contains(x.Key))?.Key;
        bool Failed(Plan p)=>mem.Log.LastOrDefault(x=>x.Id==Id&&x.Key==p&&(!x.Trial||x.Scope==mem.Scope&&x.Result!=Outcome.Inconclusive))?.Ok==false;
        var baseline=known!=null&&!Failed(known)?known:plans.FirstOrDefault(x=>x.Profile=="standard"&&!Failed(x));
        if(baseline==null){Selected=Choice.Alternative;return plans.FirstOrDefault(p=>!Failed(p))??plans[0];}
        var best=plans.FirstOrDefault(p=>!Failed(p))??baseline;
        var score=mem.History(Id,best);
        bool switchPlan=score.Gains>=2&&score.Weight>=.6&&score.Score>=mem.History(Id,baseline).Score+5;
        Selected=switchPlan?Choice.Evidence:baseline==known?Choice.Known:Choice.Default;
        return switchPlan?best:baseline;
    }

    // Three balanced blocks after a full unscored warm-up. No changes to the configured endpoint.
    public async Task<int> Compare(ProxyEndpoint reserved,CancellationToken cancel){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        try{
            if(Stage!=Stage.Idle||Id=="")throw new EngineException(Fault.Conflict);
            var plans=session.Candidates(3,ByeDpi.Id).Where(p=>!BrowserProfile(p)).Distinct().Take(2).ToArray();
            if(plans.Length!=2)throw new EngineException(Fault.Unsupported);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromSeconds(110));
            var t=timeout.Token;
            var test=new Validation(Id);
            var engines=new[]{new ByeDpi(),new ByeDpi()};
            var slots=engines.Select(x=>new Adapters([x])).ToArray();
            var cpu=new int[2];
            var kib=new int[2];
            var elapsed=new int[2];
            var samples=new List<Reading>();
            var scope=mem.Scope;
            async Task Run(int round,int route){
                t.ThrowIfCancellationRequested();
                if(mem.Network()!=Id)throw new EngineException(Fault.Conflict);
                var engine=route==0?null:engines[route-1];
                var profile=route==0?"baseline":plans[route-1].Profile;
                report(Phase.Test,profile+" · "+round+"/3");
                using var process=engine?.Pid is int pid?Process.GetProcessById(pid):null;
                var start=process?.TotalProcessorTime;
                var clock=Stopwatch.StartNew();
                var batch=await test.Round(round,profile,engine,t,Benchmark.Targets(scope));
                if(round==0)return;
                samples.AddRange(batch);
                if(process!=null&&!process.HasExited){
                    process.Refresh();
                    cpu[route-1]+=(int)(process.TotalProcessorTime-start!.Value).TotalMilliseconds;
                    kib[route-1]=Math.Max(kib[route-1],(int)(process.WorkingSet64/1024));
                    elapsed[route-1]+=(int)clock.ElapsedMilliseconds;
                }
            }
            try{
                await Run(0,0);
                for(int i=0;i<2;i++){
                    var engine=engines[i];
                    using(var picker=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0)){
                        picker.Start();
                        var port=((System.Net.IPEndPoint)picker.LocalEndpoint).Port;
                        if(port==reserved.Port)throw new EngineException(Fault.Port);
                        engine.Configure(new("127.0.0.1",port));
                    }
                    try{await slots[i].Start(plans[i],t);}
                    catch(EngineException e){
                        mem.Log.Add(new(Id,Mode.Direct,3,false,null,false,DateTime.UtcNow,ByeDpi.Id,plans[i].Profile,
                            true,Result:Outcome.Failed,StartFault:e.Kind,Scope:scope));
                        if(mem.Log.Count>400)mem.Log.RemoveAt(0);
                        save();throw;
                    }
                    await Run(0,i+1);
                }
                for(int round=1;round<=3;round++)
                    foreach(int route in Benchmark.Order(round))await Run(round,route);
            }finally{
                await Task.WhenAll(slots.Select(x=>x.Stop()));
            }
            t.ThrowIfCancellationRequested();
            if(mem.Network()!=Id)throw new EngineException(Fault.Conflict);
            var data=samples.ToArray();
            var baseline=Metrics.From(data.Where(x=>x.Profile=="baseline"));
            test.Commit(mem,Origin.Benchmark);
            int passed=0;
            for(int i=0;i<plans.Length;i++){
                var plan=plans[i];
                var metrics=Metrics.From(data.Where(x=>x.Profile==plan.Profile));
                var outcome=Benchmark.Assess(data,plan.Profile,scope);
                bool ok=metrics.Passed==metrics.Count;
                if(ok)passed++;
                mem.Log.Add(new(Id,Mode.Direct,plan.Mask,ok,(int?)metrics.Median,false,DateTime.UtcNow,plan.Adapter,
                    plan.Profile,true,elapsed[i],outcome,(int?)baseline.Median,metrics.Timeouts>0,cpu[i],kib[i],
                    Paired:true,Session:data[0].Run,Scope:scope));
            }
            if(mem.Log.Count>400)mem.Log.RemoveRange(0,mem.Log.Count-400);
            save();return passed;
        }catch(OperationCanceledException) when(!cancel.IsCancellationRequested){throw new EngineException(Fault.Timeout);}
        finally{Volatile.Write(ref busy,0);}
    }

    void Append(Plan plan,bool ok,int? ms,bool repair,bool trial=false,int? elapsed=null,
        Outcome outcome=Outcome.Unpaired,int? baseline=null,bool timedOut=false,int? cpu=null,int? memory=null,RepairCause reason=RepairCause.None,int? affected=null){
        // Smart samples already checked both sides of Read and the network generation.
        if(affected==null)CheckNetwork();
        if(Id=="")return;
        mem.Log.Add(new(Id,Mode.Direct,plan.Mask,ok,ms,repair,DateTime.UtcNow,plan.Adapter,plan.Profile,trial,elapsed,outcome,baseline,timedOut,cpu,memory,reason,trial,Affected:affected));
        if(mem.Log.Count>400)mem.Log.RemoveAt(0);
        save();
    }

    // One recovery cycle per monitoring session. No silent direct fallback.
    public async Task<bool> Repair(Plan failed,bool processLost,CancellationToken cancel){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        try{
            if(Repairs!=0||failed==Plan.Direct||failed.Mask!=3)return false;
            Repairs++;
            if(processLost)Append(failed,false,null,true,reason:RepairCause.ProcessLost);
            report(Phase.Recover,"repair");
            var previous=snapshotNetwork==Id?Snapshot:null;
            await session.Stop();
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(TimeSpan.FromSeconds(65));
            await Task.Delay(1500,limit.Token);
            var plans=Ranked(failed.Adapter).ToList();
            var alternative=plans.FirstOrDefault(p=>p!=failed&&mem.Log.LastOrDefault(x=>x.Id==Id&&x.Key==p&&(stableNetwork==null||!x.Trial))?.Ok==true);
            var first=processLost?failed:alternative??failed;
            foreach(var plan in new[]{first,previous}.OfType<Plan>().Distinct()){
                if(!plans.Contains(plan))continue;
                if(plan!=first)RolledBack=true;
                var reason=RolledBack?RepairCause.Rollback:processLost?RepairCause.ProcessLost:RepairCause.ServiceFailure;
                var clock=Stopwatch.StartNew();
                try{
                    CheckNetwork();
                    await session.Start(plan,limit.Token);
                    var a=await Read(limit.Token);
                    var b=await Read(limit.Token);
                    bool ok=a.Good&&b.Good&&session.Confirm();
                    Append(plan,ok,b.Ms,true,false,(int)clock.ElapsedMilliseconds,timedOut:a.TimedOut||b.TimedOut,reason:reason);
                    if(ok){Selected=RolledBack?Choice.Rollback:Choice.Repair;Snapshot=plan;snapshotNetwork=Id;return true;}
                }catch(EngineException e) when(e.Kind is Fault.Exited or Fault.Handshake or Fault.Timeout){
                    Append(plan,false,null,true,false,(int)clock.ElapsedMilliseconds,timedOut:e.Kind==Fault.Timeout,reason:reason);
                }
                await session.Stop();
            }
            return false;
        }catch(OperationCanceledException) when(!cancel.IsCancellationRequested){await session.Stop();throw new EngineException(Fault.Timeout);}
        catch{await session.Stop();throw;}
        finally{Volatile.Write(ref busy,0);}
    }
}
