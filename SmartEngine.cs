namespace Flow;

partial class Core
{
    Func<bool>? stableNetwork;
    long quietUntil;
    int generation;
    internal void NetworkTransition(bool power=false){
        Interlocked.Increment(ref generation);
        long now=Environment.TickCount64,until=now+(power?5000:1800);
        long old;
        do{
            old=Volatile.Read(ref quietUntil);
            if(old>=until)return;
        }while(Interlocked.CompareExchange(ref quietUntil,until,old)!=old);
    }
    internal async Task<bool> WaitForNetwork(CancellationToken t){
        for(int i=0;i<3;i++){
            t.ThrowIfCancellationRequested();
            long remaining=Volatile.Read(ref quietUntil)-Environment.TickCount64;
            if(remaining<=0)return true;
            await Task.Delay(TimeSpan.FromMilliseconds(remaining),t);
        }
        return Environment.TickCount64>=Volatile.Read(ref quietUntil);
    }
    internal void GuardNetwork(Func<bool>? stable)=>stableNetwork=stable;
    void CheckNetwork(){
        if(stableNetwork!=null&&(Id.Length==0||!stableNetwork()))throw new EngineException(Fault.Conflict);
    }

    // Affected bits on a successful check indicate a transient failure.
    internal readonly record struct Trend(int Count,int Failures,int Transient,int? MedianMs){
        internal int Interval(int? ms){
            if(Count<3)return 60;
            if(MedianMs is int typical&&ms>Math.Max(500,typical*2))return 45;
            return (Failures+Transient)*4>=Count?60:120;
        }
    }
    internal Trend HistoryFor(string network,Plan plan){
        var rows=mem.Log.Where(x=>x.Id==network&&x.Affected!=null&&!x.Trial&&x.Key==plan).TakeLast(24).ToArray();
        var times=rows.Where(x=>x.Ok&&x.Ms.HasValue).Select(x=>x.Ms!.Value).Order().ToArray();
        var n=times.Length;
        return new(rows.Length,rows.Count(x=>!x.Ok),rows.Count(x=>x.Ok&&x.Affected>0),
            n==0?null:(times[(n-1)/2]+times[n/2])/2);
    }
    internal int SmartDelay()=>HistoryFor(Id,Current).Interval(Last?.Ms);

    void Learn(Plan plan,bool ok,int affected,RepairCause cause,int elapsed){
#if !FLOW_TESTS
        if(Last==null||stableNetwork==null||Id==""||Suppress(Last))return;
        var last=mem.Log.LastOrDefault(x=>x.Id==Id&&x.Key==plan&&x.Affected!=null&&!x.Trial);
        if(cause==RepairCause.None&&last!=null&&last.Ok==ok&&last.Affected==affected&&
            (!ok||Remembered()==plan)&&DateTime.UtcNow-last.At<TimeSpan.FromMinutes(2))return;
        Append(plan,ok,Last.Ms,cause!=RepairCause.None,elapsed:elapsed,timedOut:Last.TimedOut,reason:cause,affected:affected);
#endif
    }

    internal Plan? Remembered()=>Id==""?null:mem.Log.LastOrDefault(x=>x.Id==Id&&x.Ok&&!x.Trial&&x.Affected!=null&&
        (x.Key==Plan.Direct||x.Key==Flowseal.Trial))?.Key;

    internal static Plan? SmartChoice(Plan current,bool? verified,bool available){
        if(current!=Plan.Direct&&current!=Flowseal.Trial)throw new EngineException(Fault.Conflict);
        if(verified!=false)return current;
        if(current==Flowseal.Trial)return Plan.Direct;
        return available?Flowseal.Trial:null;
    }

    internal bool BeginAltRecovery(){
        if(Current!=Flowseal.Trial||Repairs!=0)return false;
        Repairs++;
        report(Phase.Recover,"altRetry");
        return true;
    }
    internal void MarkRollback()=>RolledBack=true;

    long failedAt;
    string? failedNetwork;
    int failedGeneration;
    internal bool RecentDirectFailure()=>Current==Plan.Direct&&Id!=""&&Id==failedNetwork&&
        failedGeneration==Volatile.Read(ref generation)&&Environment.TickCount64-failedAt<30000;

    internal static int RetrySeconds(int retry)=>retry switch{0=>10,1=>20,_=>60};
    internal async Task<bool?> AltHealth(CancellationToken t){
        if(Current!=Flowseal.Trial||!session.Healthy)throw new EngineException(Fault.Exited);
        var result=await SmartMeasure(t);
        if(result!=false)return result;
        if(!BeginAltRecovery())return false;
        await Task.Delay(1000,t);
        return await SmartMeasure(t,RepairCause.ServiceFailure);
    }

    // On ALT12, false is reserved for confirmed loss of BOTH services.
    internal async Task<bool?> SmartMeasure(CancellationToken cancel,RepairCause cause=RepairCause.None){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        long start=Environment.TickCount64;
        var plan=Current;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(cause==RepairCause.ServiceFailure?10000:20000);
        var t=limit.Token;
        failedNetwork=null;
        try{
            var epoch=Volatile.Read(ref generation);
            Last=null;
            if(!await WaitForNetwork(t))return null;
            if(plan!=Plan.Direct&&plan!=Flowseal.Trial)throw new EngineException(Fault.Conflict);
            Sample? previous=null;
            int affected=0;
            for(int i=0;i<3;i++){
                if(previous!=null&&(!previous.Good||cause!=RepairCause.None))await Task.Delay(500 << (i-1),t);
                if(epoch!=Volatile.Read(ref generation)){Last=null;return null;}
                var sample=await Read(t);
                if(epoch!=Volatile.Read(ref generation)){Last=null;return null;}
                if(plan!=Plan.Direct&&!session.Healthy)throw new EngineException(Fault.Exited);
                if(Suppress(sample))return null;
                affected|=sample.Mask;
                if(plan==Flowseal.Trial&&sample.Partial)return null;
                if(sample.Good&&(plan==Flowseal.Trial||previous?.Good==true||cause==RepairCause.None)){
                    if(plan!=Plan.Direct&&!Alive&&!session.Confirm())throw new EngineException(Fault.Exited);
                    if(plan!=Plan.Direct){Snapshot=plan;snapshotNetwork=Id;}
                    Learn(plan,true,affected,cause,(int)(Environment.TickCount64-start));
                    return true;
                }
                if((previous!=null&&(previous.Mask&sample.Mask)!=0)||plan==Flowseal.Trial&&cause==RepairCause.ServiceFailure){
                    Learn(plan,false,previous==null?sample.Mask:previous.Mask&sample.Mask,cause,(int)(Environment.TickCount64-start));
                    if(plan==Plan.Direct&&cause==RepairCause.None){
                        failedAt=Environment.TickCount64;failedGeneration=epoch;failedNetwork=Id;
                    }
                    return false;
                }
                previous=sample;
            }
            return null;
        }catch(OperationCanceledException) when(!cancel.IsCancellationRequested&&limit.IsCancellationRequested){
            Last=null;HealthTiming.Record("deadline",start,cause.ToString());return null;
        }finally{
            Volatile.Write(ref busy,0);
            HealthTiming.Record(plan.Adapter+"."+cause,start,cancel.IsCancellationRequested?"cancelled":Last is {} observed?"mask="+observed.Mask:"unknown");
        }
    }

}
