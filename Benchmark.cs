namespace Flow;

enum BenchSet { All, Discord, YouTube }
record Metrics(int Count,int Passed,int Changes,int Transitions,int Timeouts,double? Median,int? P95)
{
    public double Rate=>Passed/(double)Math.Max(1,Count);
    public double Stability=>Transitions==0?.5:1-Changes/(double)Transitions;
    public (double Low,double High) Interval{
        get{
            if(Count==0)return (0,1);
            const double z=1.96;
            double den=1+z*z/Count,center=Rate+z*z/(2*Count);
            double radius=z*Math.Sqrt((Rate*(1-Rate)+z*z/(4*Count))/Count);
            return (Math.Max(0,(center-radius)/den),Math.Min(1,(center+radius)/den));
        }
    }
    public static Metrics From(IEnumerable<Reading> rows){
        var a=rows.ToArray();
        var times=a.Where(x=>x.Ok).Select(x=>x.Ms).Order().ToArray();
        int n=times.Length,changes=0,pairs=0;
        foreach(var group in a.GroupBy(x=>(x.Run,x.Profile,x.Destination))){
            var g=group.OrderBy(x=>x.Round).ToArray();
            for(int i=1;i<g.Length;i++){
                pairs++;
                if(g[i].Ok!=g[i-1].Ok)changes++;
            }
        }
        return new(a.Length,n,changes,pairs,a.Count(x=>x.Timeout),
            n==0?null:(times[(n-1)/2]+times[n/2])/2d,n<20?null:times[(int)Math.Ceiling(.95*n)-1]);
    }
}

static class Benchmark
{
    internal static readonly int[] Weights=[40,15,10,5,10,10,10];
    public static Target[] Targets(BenchSet set)=>set switch{
        BenchSet.All=>[Target.Control,Target.Discord,Target.YouTube],
        BenchSet.Discord=>[Target.Control,Target.Discord],
        BenchSet.YouTube=>[Target.Control,Target.YouTube],
        _=>throw new ArgumentOutOfRangeException(nameof(set))
    };
    public static int[] Order(int round)=>round switch{
        0 or 1=>[0,1,2],2=>[1,2,0],3=>[2,0,1],_=>throw new ArgumentOutOfRangeException(nameof(round))
    };
    public static Outcome Assess(Reading[] data,string profile,BenchSet set){
        var targets=Targets(set);
        var rows=data.Where(x=>x.Round>0).ToArray();
        if(rows.Length!=targets.Length*9||rows.Select(x=>(x.Network,x.Run)).Distinct().Count()!=1||
           rows.Any(x=>!x.Valid()||x.Round>3||!targets.Contains(x.Destination))||
           rows.DistinctBy(x=>(x.Destination,x.Profile,x.Round)).Count()!=rows.Length)return Outcome.Inconclusive;
        if(rows.Any(x=>x.Destination==Target.Control&&!x.Ok||x.Error==Failure.AddressChanged))return Outcome.Inconclusive;
        var direct=rows.Where(x=>x.Profile=="baseline").ToArray();
        if(rows.Any(x=>x.Profile==profile&&!x.Ok)){
            if(direct.Any(x=>x.Error is Failure.Dns or Failure.Server or Failure.Auth or Failure.RateLimit or Failure.Denied))
                return Outcome.Inconclusive;
            return Outcome.Failed;
        }
        if(direct.All(x=>x.Ok))return Outcome.AlreadyDirect;
        if(direct.Any(x=>!x.Ok&&(x.Error is not (Failure.Tcp or Failure.Tls)||
            x.Timeout&&!(x.Error==Failure.Tls&&x.Tcp==true&&x.Tls==false))))return Outcome.Inconclusive;
        return direct.Where(x=>!x.Ok).GroupBy(x=>(x.Destination,x.Error)).Any(g=>g.Count()>=2)
            ?Outcome.Improved:Outcome.Inconclusive;
    }
    public static double Rating(Metrics m,double confidence,double recovery,double cost){
        if(m.Count==0)return 50;
        static double Speed(double? ms)=>ms is double v?1000d/(1000+v):.5;
        double[] components=[m.Rate,m.Stability,Speed(m.Median),Speed(m.P95),1-m.Timeouts/(double)m.Count,1-recovery,1-cost];
        double raw=components.Select((v,i)=>Weights[i]*Math.Clamp(v,0,1)).Sum();
        return 50+Math.Clamp(confidence,0,1)*(raw-50);
    }
    public static Evidence History(Memory mem,string id,Plan plan,Observation[] history){
        var trials=history.Where(x=>x.Session!=null&&x.Scope==mem.Scope).Take(3).ToArray();
        var runs=trials.Select(x=>x.Session!.Value).ToHashSet();
        var measured=mem.Readings.Where(x=>x.Network==id&&x.Source==Origin.Benchmark&&x.Round>0&&
            runs.Contains(x.Run)&&x.Profile==plan.Profile).ToArray();
        var m=Metrics.From(measured);
        int rounds=measured.DistinctBy(x=>(x.Run,x.Round)).Count();
        double support=rounds/(rounds+4d);
        var present=trials.Where(x=>measured.Any(y=>y.Run==x.Session)).ToArray();
        double cost=present.Where(x=>x.CpuMs.HasValue&&x.WorkingKiB.HasValue)
            .Select(x=>.5*Math.Min(1,x.CpuMs!.Value/250d)+.5*Math.Min(1,x.WorkingKiB!.Value/32768d)).DefaultIfEmpty(.5).Average();
        double recovery=history.Count(x=>x.Recovery)/(double)Math.Max(1,history.Length);
        return new(Rating(m,support,recovery,cost),history.Length,history.Count(x=>x.Ok),support,
            present.Where(x=>x.Ok&&x.Result==Outcome.Improved).DistinctBy(x=>x.Session).Count(),m.Timeouts,m.Changes);
    }
}
