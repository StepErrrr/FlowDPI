namespace Flow;

partial class Core
{
    Func<bool>? stableNetwork;
    internal void GuardNetwork(Func<bool>? stable)=>stableNetwork=stable;
    void CheckNetwork(){
        if(stableNetwork!=null&&(Id.Length==0||!stableNetwork()))throw new EngineException(Fault.Conflict);
    }

    internal Plan? Remembered()=>Id==""?null:mem.Log.LastOrDefault(x=>x.Id==Id&&x.Ok&&!x.Trial&&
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

    // Two consecutive failures of the same service are required before recovery.
    // Unknown connectivity and intermittent results leave the current engine alone.
    internal async Task<bool?> SmartMeasure(CancellationToken t){
        if(Interlocked.Exchange(ref busy,1)!=0)throw new InvalidOperationException("busy");
        try{
            var plan=Current;
            if(plan!=Plan.Direct&&plan!=Flowseal.Trial)throw new EngineException(Fault.Conflict);
            Sample? previous=null;
            for(int i=0;i<3;i++){
                var sample=await Read(t);
                if(Suppress(sample))return null;
                if(plan!=Plan.Direct&&!session.Healthy)throw new EngineException(Fault.Exited);
                if(sample.Good&&(previous?.Good==true||Alive&&Repairs==0||plan==Plan.Direct)){
                    if(plan!=Plan.Direct&&!Alive&&!session.Confirm())throw new EngineException(Fault.Exited);
                    if(plan!=Plan.Direct){Snapshot=plan;snapshotNetwork=Id;}
                    var latest=mem.Log.LastOrDefault(x=>x.Id==Id&&!x.Trial&&x.Key==plan);
                    if(Remembered()!=plan||latest?.Ok!=true||DateTime.UtcNow-latest.At>TimeSpan.FromMinutes(30))Record(plan,true,Repairs>0);
                    return true;
                }
                if(previous!=null&&(previous.Mask&sample.Mask)!=0){
                    Record(plan,false,Repairs>0);
                    return false;
                }
                previous=sample;
            }
            return null;
        }finally{Volatile.Write(ref busy,0);}
    }

}
