namespace Flow;

partial class Core
{
    Func<bool>? stableNetwork;
    internal void GuardNetwork(Func<bool>? stable)=>stableNetwork=stable;
    void CheckNetwork(){
        if(stableNetwork!=null&&(Id.Length==0||!stableNetwork()))throw new EngineException(Fault.Conflict);
    }

    // Only completed service measurements from this network, never browser trials or benchmarks.
    internal Plan? Remembered(bool allowFlowseal){
        if(Id=="")return null;
        var plans=Ranked(ByeDpi.Id).ToHashSet();
        if(allowFlowseal)plans.Add(Flowseal.Trial);
        return mem.Log.AsEnumerable().Reverse()
            .Where(x=>x.Id==Id&&!x.Trial&&plans.Contains(x.Key))
            .DistinctBy(x=>x.Key).FirstOrDefault(x=>x.Ok)?.Key;
    }

    // Two consecutive failures of the same service are required before recovery.
    // Unknown connectivity and intermittent results leave the current engine alone.
    internal async Task<bool?> SmartMeasure(CancellationToken t){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        try{
            var plan=Current;
            Sample? previous=null;
            for(int i=0;i<3;i++){
                var sample=await Read(t);
                if(Suppress(sample))return null;
                if(plan!=Plan.Direct&&!session.Healthy)throw new EngineException(Fault.Exited);
                if(sample.Good&&(previous?.Good==true||Alive||plan==Plan.Direct)){
                    if(plan!=Plan.Direct&&!Alive&&!session.Confirm())throw new EngineException(Fault.Exited);
                    if(plan!=Plan.Direct){Snapshot=plan;snapshotNetwork=Id;}
                    var latest=mem.Log.LastOrDefault(x=>x.Id==Id&&!x.Trial&&x.Key==plan);
                    if(latest?.Ok!=true||DateTime.UtcNow-latest.At>TimeSpan.FromMinutes(30))Record(plan,true,false);
                    return true;
                }
                if(previous!=null&&(previous.Mask&sample.Mask)!=0){
                    Record(plan,false,false);
                    return false;
                }
                previous=sample;
            }
            return null;
        }finally{Volatile.Write(ref busy,0);}
    }

    internal async Task<bool> SmartStart(CancellationToken t){
        if(Stage!=Stage.Idle)throw new EngineException(Fault.Conflict);
        var known=Remembered(false);
        var plans=Ranked(ByeDpi.Id).OrderByDescending(p=>p==known).Take(2).ToArray();
        foreach(var plan in plans){
            CheckNetwork();
            report(Phase.Test,plan.Adapter+" · "+plan.Profile);
            try{
                t.ThrowIfCancellationRequested();
                await session.Start(plan,t);
                var result=await SmartMeasure(t);
                if(result==true){Selected=plan==known?Choice.Known:Choice.Default;return true;}
                if(result==null)return false;
            }catch(EngineException e) when(e.Kind is Fault.Exited or Fault.Handshake or Fault.Timeout){
                Append(plan,false,null,false,timedOut:e.Kind==Fault.Timeout);
            }finally{
                if(!Alive)await session.Stop();
            }
        }
        return false;
    }
}
