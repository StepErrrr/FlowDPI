namespace Flow;

enum AltState { Stopped, Starting, AwaitingUac, Running, Stopping, Error }

// Only a user-initiated connection or trial can request the elevated worker.
sealed class Flowseal : IEngine
{
#if YT_ALT12
    internal const string ProfileId="general-yt-alt12";
#else
    internal const string ProfileId="general";
#endif
    internal static readonly Plan Trial = new("flowseal",ProfileId,3);
    internal const string ZipHash="D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70";
#if NATIVE_KIT
    public static bool Installed => true;
#else
    const string ScriptHash="6FADEE7826A45A752205E169DEEC20DBA333AA2E17DEF3E18D3AD553EA7C7D1B";
    static string Script => Path.Combine(AppContext.BaseDirectory,"trial","Test-Flowseal.ps1");
    public static bool Installed => File.Exists(Script);
#endif
    public Capabilities Capabilities { get; } = new(Trial.Adapter,3,[Trial.Profile],true,true);
    public string? Archive { get; private set; }
#if NATIVE_KIT
    internal const string PackageName="zapret-discord-youtube-2.0.0.zip";
    internal static string PackagePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "StepErrrr","FlowDPI","engines","Flowseal","2.0.0",PackageName);
    internal Fault PackageFault {get;private set;}=Fault.Missing;

    static void CheckPackage(string path){
        if(KitWorker.Verify(path)!=41)throw new EngineException(Fault.Integrity);
    }

    // Keep the original pinned container intact. Only the approved worker stages executables.
    internal void Import(string source,string? destination=null){
        if(worker!=null||Blocked)throw new EngineException(Fault.Conflict);
        if(!source.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))throw new EngineException(Fault.Arguments);
        string target=destination??PackagePath;
        using var locked=LockFile(source,ZipHash);
        CheckPackage(source);
        if(!string.Equals(source,target,StringComparison.OrdinalIgnoreCase)){
            string dir=Path.GetDirectoryName(target)!;
            Directory.CreateDirectory(dir);
            if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)||
               File.Exists(target)&&File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
                throw new EngineException(Fault.Integrity);
            string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".zip");
            try{
                File.Copy(source,temp,false);
                CheckPackage(temp);
                File.Move(temp,target,true);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        CheckPackage(target);
        Archive=target;
        PackageFault=Fault.None;
    }

    internal const string ReleaseUrl="https://github.com/Flowseal/zapret-discord-youtube/releases/download/2.0.0/"+PackageName;
    const int PackageBytes=1795254;
    internal static async Task<byte[]> FetchPackage(CancellationToken t){
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
            MaxResponseContentBufferSize=PackageBytes,Timeout=TimeSpan.FromSeconds(30)};
        using var first=await client.GetAsync(ReleaseUrl,t);
        if(first.StatusCode==System.Net.HttpStatusCode.OK)return await first.Content.ReadAsByteArrayAsync(t);
        if(first.StatusCode!=System.Net.HttpStatusCode.Found||first.Headers.Location is not
           {IsAbsoluteUri:true,Scheme:"https",Host:"release-assets.githubusercontent.com",IsDefaultPort:true,UserInfo:""} url)
            throw new HttpRequestException();
        using var asset=await client.GetAsync(url,t);
        if(asset.StatusCode!=System.Net.HttpStatusCode.OK)throw new HttpRequestException();
        return await asset.Content.ReadAsByteArrayAsync(t);
    }

    internal async Task EnsurePackage(string sidecar,string destination,CancellationToken t,Func<CancellationToken,Task<byte[]>> fetch){
        t.ThrowIfCancellationRequested();
        if(worker!=null||Blocked)throw new EngineException(Fault.Conflict);
        if(Discover(sidecar,destination))return;
        if(PackageFault==Fault.Conflict)throw new EngineException(Fault.Permissions);
        long start=Environment.TickCount64;
        byte[] bytes;
        try{bytes=await fetch(t);}
        catch(OperationCanceledException) when(!t.IsCancellationRequested){throw new EngineException(Fault.Timeout);}
        catch(HttpRequestException){throw new EngineException(Fault.Download);}
        finally{HealthTiming.Record("alt.download",start);}
        t.ThrowIfCancellationRequested();
        if(bytes.Length!=PackageBytes||Convert.ToHexString(SHA256.HashData(bytes))!=ZipHash)
            throw new EngineException(Fault.Integrity);
        string dir=Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(dir);
        if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))throw new EngineException(Fault.Integrity);
        string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".zip");
        bool owned=false;
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                owned=true;
                stream.Write(bytes);
            }
            t.ThrowIfCancellationRequested();
            Import(temp,destination);
        }finally{if(owned)File.Delete(temp);}
    }

    internal bool Discover(string sidecar,string? destination=null){
        if(worker!=null||Blocked)return false;
        string target=destination??PackagePath;
        Archive=null;
        PackageFault=Fault.Missing;
        foreach(var path in new[]{target,sidecar}){
            if(!File.Exists(path))continue;
            try{
                if(path==target){CheckPackage(path);Archive=path;PackageFault=Fault.None;}
                else Import(path,target);
                return true;
            }
            catch(Exception e) when(e is InvalidDataException or IOException or UnauthorizedAccessException){
                PackageFault=e is EngineException or InvalidDataException?Fault.Integrity:Fault.Conflict;
            }
        }
        return false;
    }
#endif
    public bool Blocked { get; private set; }
    Process? worker;
    internal AltState State {get;private set;}
    internal Action? Changed;
    internal void SetState(AltState state){
        if(State==state)return;
        State=state;
        Changed?.Invoke();
    }
    internal int? ExitCode {get;private set;}
    internal static Fault WorkerFailure(int code){
        if(code>=64&&Enum.IsDefined((Fault)(code-64))&&code!=64)return (Fault)(code-64);
        return code switch{
            2=>Fault.Permissions,4=>Fault.OldStage,5=>Fault.Integrity,6 or 8=>Fault.Exited,
            7=>Fault.Driver,9=>Fault.Busy,_=>Fault.Worker
        };
    }
#if NATIVE_KIT
    internal static async Task EnsureHost(CancellationToken t){
        if(KitSystem.Admin)throw new EngineException(Fault.ElevatedUI);
        long start=Environment.TickCount64;
        Fault host;
        try{host=await Task.Run(()=>KitSystem.Preflight(out _),t).WaitAsync(TimeSpan.FromSeconds(8),t);}
        finally{HealthTiming.Record("alt.preflight",start);}
        t.ThrowIfCancellationRequested();
        if(host!=Fault.None)throw new EngineException(host);
    }
#endif
    EventWaitHandle? ready,stop,dirty,renew;
    internal void Renew(){
        if(!Healthy()||renew==null)throw new EngineException(Fault.Exited);
        renew.Set();
    }
    public Fault Detect() => Blocked ? Fault.Cleanup : Archive==null ? Fault.Missing :
        Healthy() ? Fault.None : Fault.DriverMissing;
    public Fault Validate(Plan p) => p==Trial ? Fault.None : Fault.Unsupported;
    public AdapterReport Diagnostics() => new(Detect(),null,false,Healthy());
    public bool Healthy() => worker is { HasExited:false } && ready!.WaitOne(0) && dirty!.WaitOne(0);
    public Task Initialize(Plan p,CancellationToken t) => Start(p,t);
    public Task Start(Plan p,CancellationToken t)
    {
        t.ThrowIfCancellationRequested();
        if(p!=Trial || !Healthy())throw new EngineException(Fault.DriverMissing);
        return Task.CompletedTask;
    }
    public Task<Sample> Measure(Func<CancellationToken,Task<Sample>> direct,CancellationToken t)
        => Healthy()?direct(t):throw new EngineException(Fault.Exited);

    internal static FileStream LockFile(string path,string expected)
    {
        if(!Path.IsPathFullyQualified(path) || path.Length>245 || path[1]!=':' ||
           new DriveInfo(path[..3]).DriveType!=DriveType.Fixed ||
           File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new EngineException(Fault.Integrity);
        var file=File.OpenRead(path);
        try{
            if(file.Length>2000000 || Convert.ToHexString(SHA256.HashData(file))!=expected)
                throw new EngineException(Fault.Integrity);
            return file;
        }catch{file.Dispose();throw;}
    }
    public void Configure(string path)
    {
        if(worker!=null || Blocked)throw new EngineException(Fault.Conflict);
        if(!path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))throw new EngineException(Fault.Arguments);
#if !NATIVE_KIT
        using var script=LockFile(Script,ScriptHash);
#endif
        using var zip=LockFile(path,ZipHash);
        Archive=path;
    }
    internal static ProcessStartInfo Request(string archive,string id,bool smart=false)
    {
#if NATIVE_KIT
        var psi=new ProcessStartInfo(Environment.ProcessPath!){WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,Verb="runas"};
        foreach(var arg in new[]{smart?"--flowseal-smart":"--flowseal-session",archive,id,Environment.ProcessId.ToString()})
#else
        var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,Verb="runas",
            WindowStyle=ProcessWindowStyle.Hidden };
        foreach(var arg in new[]{"-NoProfile","-NonInteractive","-File",Script,"-Archive",archive,"-SessionId",id,"-ParentId",Environment.ProcessId.ToString()})
#endif
            psi.ArgumentList.Add(arg);
        return psi;
    }
    public async Task Prepare(CancellationToken t,bool smart=false)
    {
        t.ThrowIfCancellationRequested();
        if(worker!=null)throw new EngineException(Fault.Busy);
        if(Blocked)throw new EngineException(Fault.Cleanup);
        if(Archive==null)throw new EngineException(Fault.Missing);
        ExitCode=null;
        SetState(AltState.Starting);
#if !NATIVE_KIT
        using var script=LockFile(Script,ScriptHash);
#elif !FLOW_TESTS
        await EnsureHost(t);
#endif
        using var zip=LockFile(Archive,ZipHash);
        string id=Guid.NewGuid().ToString("N");
        EventWaitHandle Signal(string name)=>new(false,EventResetMode.ManualReset,@"Local\FlowDPI-"+id+"-"+name);
        ready=Signal("ready");stop=Signal("stop");dirty=Signal("dirty");
        using var cancelStartup=t.Register(()=>stop.Set());
        if(smart)renew=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FlowDPI-"+id+"-renew");
        var psi=Request(Archive,id,smart);
#if FLOW_TESTS
        // Never allow a test build to invoke runas.
        psi=new ProcessStartInfo(Environment.ProcessPath!,"--test --trial-stub "+id){UseShellExecute=false,CreateNoWindow=true};
#endif
        SetState(AltState.AwaitingUac);
        long launched=Environment.TickCount64;
        try{
#if FLOW_TESTS
            if(Environment.GetEnvironmentVariable("FLOWDPI_STUB_FAILURE")=="cancel")throw new System.ComponentModel.Win32Exception(1223);
#endif
            worker=await Task.Run(()=>Process.Start(psi),t) ?? throw new EngineException(Fault.Worker);
        }
        catch(System.ComponentModel.Win32Exception e) when(e.NativeErrorCode==1223){throw new EngineException(Fault.ApprovalCancelled);}
        finally{HealthTiming.Record("alt.elevation",launched);}
        t.ThrowIfCancellationRequested();
        SetState(AltState.Starting);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(t);
        limit.CancelAfter(TimeSpan.FromSeconds(35));
        long waiting=Environment.TickCount64;
        try{
            while(!Healthy()){
                if(worker.HasExited)throw new EngineException(WorkerFailure(worker.ExitCode));
                await Task.Delay(150,limit.Token);
            }
        }catch(OperationCanceledException) when(!t.IsCancellationRequested){throw new EngineException(Fault.Timeout);}
        finally{HealthTiming.Record("alt.ready",waiting,Healthy()?"ready":"failed");}
    }
    public async Task Wait(CancellationToken t)
    {
        var child=worker!;
        var exit=child.WaitForExitAsync(t);
        while(!exit.IsCompleted&&Healthy()){
            t.ThrowIfCancellationRequested();
            await Task.WhenAny(exit,Task.Delay(500,t));
        }
        SetState(AltState.Stopping);
        await exit;
        if(child.ExitCode!=0)throw new EngineException(WorkerFailure(child.ExitCode));
    }
    public async Task Stop()
    {
        SetState(AltState.Stopping);
        stop?.Set();
        if(worker!=null){
            try{await worker.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(35));}
            catch{Blocked=true;throw new EngineException(Fault.Cleanup);}
        }
    }
    public Task Cleanup()
    {
        if(worker is { HasExited:false }){
            Blocked=true;throw new EngineException(Fault.Cleanup);
        }
        Blocked|=dirty?.WaitOne(0)==true;
        if(worker!=null)ExitCode=worker.ExitCode;
        worker?.Dispose();worker=null;
        renew?.Dispose();renew=null;
        ready?.Dispose();ready=null;stop?.Dispose();stop=null;dirty?.Dispose();dirty=null;
        if(Blocked)throw new EngineException(Fault.Cleanup);
        return Task.CompletedTask;
    }
}

partial class Core
{
    int trialInFlight;
    public async Task TrialRun(Flowseal trial,CancellationToken t,Func<CancellationToken,Task>? observe=null)
    {
        if(Stage!=Stage.Idle||Interlocked.CompareExchange(ref trialInFlight,1,0)!=0)
            throw new EngineException(Fault.Busy);
        var final=AltState.Stopped;
        try{await RunOwnedTrial(trial,t,observe);}
        catch(OperationCanceledException){throw;}
        catch(EngineException e) when(e.Kind==Fault.ApprovalCancelled){throw;}
        catch{final=AltState.Error;throw;}
        finally{Interlocked.Exchange(ref trialInFlight,0);trial.SetState(final);}
    }
    async Task RunOwnedTrial(Flowseal trial,CancellationToken t,Func<CancellationToken,Task>? observe)
    {
        try{
            await trial.Prepare(t,observe!=null);
            await session.Start(Flowseal.Trial,t);
            if(!trial.Healthy())throw new EngineException(Fault.Exited);
            trial.SetState(AltState.Running);
            report(Phase.Test,"trial");
            if(observe==null)await trial.Wait(t);
            else{
                using var stop=CancellationTokenSource.CreateLinkedTokenSource(t);
                var exit=trial.Wait(stop.Token);
                var monitor=observe(stop.Token);
                var done=await Task.WhenAny(exit,monitor);
                stop.Cancel();
                try{await (done==exit?monitor:exit);}
                catch(OperationCanceledException) when(stop.IsCancellationRequested){}
                await done;
            }
        }finally{
            long start=Environment.TickCount64;
            try{
                if(Stage==Stage.Idle){try{await trial.Stop();}finally{await trial.Cleanup();}}
                else await session.Stop();
            }finally{HealthTiming.Record("alt.stop",start,trial.Blocked?"blocked":"released");}
        }
    }
}
