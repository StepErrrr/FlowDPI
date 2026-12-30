namespace Flow;

record Plan(string Adapter, string Profile, int Mask)
{
    public static readonly Plan Direct = new("direct", "baseline", 0);
    public static bool ValidKey(string? value) => value is { Length: > 0 and <= 40 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
record Capabilities(string Id, int Services, string[] Profiles, bool RequiresDriver, bool ExplicitOnly=false)
{
    public bool Supports(Plan p) => p.Adapter == Id && p.Mask is >= 1 and <= 3 &&
        (Services & p.Mask) == p.Mask && Profiles.Contains(p.Profile, StringComparer.Ordinal);
}
record AdapterReport(Fault Availability, bool? DriverRegistered, bool Conflict, bool DriverReady = false);
enum Stage { Idle, Initializing, Checking, Active, Stopping, CleanupFailed }
interface IEngine
{
    Capabilities Capabilities { get; }
    Fault Detect();
    Fault Validate(Plan plan);
    Task Initialize(Plan plan, CancellationToken cancel);
    Task Start(Plan plan, CancellationToken cancel);
    bool Healthy();
    // A proxy adapter must bind these probes to its own route.
    Task<Sample> Measure(Func<CancellationToken, Task<Sample>> direct, CancellationToken cancel);
    AdapterReport Diagnostics();
    Task Stop();
    Task Cleanup();
}

sealed class Adapters
{
    readonly Dictionary<string, IEngine> registry = new(StringComparer.Ordinal);
    IEngine? owner;
    public Plan Current { get; private set; } = Plan.Direct;
    public Stage Stage { get; private set; }
    internal bool Healthy => owner?.Healthy()==true;
    public bool Active => Stage == Stage.Active && Healthy;
    public IEnumerable<(Capabilities Info, AdapterReport Report)> Reports =>
        registry.Values.Select(a => (a.Capabilities, a.Diagnostics()));

    public Adapters(IEnumerable<IEngine> items)
    {
        foreach (var adapter in items)
        {
            var info = adapter.Capabilities;
            if (!Plan.ValidKey(info.Id) || info.Id is "direct" or "legacy" || info.Services is < 1 or > 3 ||
               info.Profiles.Length is < 1 or > 16 || !info.Profiles.All(Plan.ValidKey) ||
               info.Profiles.Distinct().Count() != info.Profiles.Length || !registry.TryAdd(info.Id, adapter))
                throw new ArgumentException("adapter");
        }
    }
    static Fault Check(IEngine a, Plan p)
    {
        if (!a.Capabilities.Supports(p)) return Fault.Unsupported;
        var fault = a.Detect();
        if (fault != Fault.None) return fault;
        var diagnostics = a.Diagnostics();
        if (diagnostics.Availability != Fault.None) return diagnostics.Availability;
        if (diagnostics.Conflict) return Fault.Conflict;
        if (a.Capabilities.RequiresDriver && !diagnostics.DriverReady) return Fault.DriverMissing;
        return a.Validate(p);
    }
    public IEnumerable<Plan> Candidates(int mask,string? requested=null)
    {
        foreach (var a in registry.Values)
        {
            if(requested==null?a.Capabilities.ExplicitOnly:a.Capabilities.Id!=requested)continue;
            foreach (var name in a.Capabilities.Profiles)
            {
                var p = new Plan(a.Capabilities.Id, name, mask);
                if (Check(a, p) == Fault.None) yield return p;
            }
        }
    }
    public async Task Start(Plan p, CancellationToken t, Action? initializing = null)
    {
        t.ThrowIfCancellationRequested();
        if (owner != null || Stage != Stage.Idle) throw new EngineException(Fault.Conflict);
        if (!registry.TryGetValue(p.Adapter, out var a)) throw new EngineException(Fault.Unsupported);
        var fault = Check(a, p);
        if (fault != Fault.None) throw new EngineException(fault);
        Stage = Stage.Initializing;
        owner = a;
        try
        {
            initializing?.Invoke();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(t);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await a.Initialize(p, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            await a.Start(p, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            if (!a.Healthy()) throw new EngineException(Fault.Exited);
            Current = p; Stage = Stage.Checking;
        }
        catch (OperationCanceledException) when (!t.IsCancellationRequested)
        {
            await Stop(); throw new EngineException(Fault.Timeout);
        }
        catch { await Stop(); throw; }
    }
    public Task<Sample> Measure(Func<CancellationToken, Task<Sample>> direct, CancellationToken t)
    {
        t.ThrowIfCancellationRequested();
        if (owner == null) return direct(t);
        if (Stage is not (Stage.Checking or Stage.Active)) throw new EngineException(Fault.Cleanup);
        return owner.Measure(direct, t);
    }
    public bool Confirm()
    {
        if (Stage != Stage.Checking || owner?.Healthy() != true) return false;
        Stage = Stage.Active; return true;
    }
    public async Task Stop()
    {
        var a = owner;
        if (a == null) return;
        Stage = Stage.Stopping;
        try
        {
            try { await a.Stop(); }
            finally { await a.Cleanup(); }
            if (a.Healthy()) throw new EngineException(Fault.Cleanup);
            owner = null; Current = Plan.Direct; Stage = Stage.Idle;
        }
        catch { Stage = Stage.CleanupFailed; throw new EngineException(Fault.Cleanup); }
    }
}
