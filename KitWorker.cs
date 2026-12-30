#if NATIVE_KIT
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
namespace Flow;

static class KitWorker
{
    const string Prefix="zapret-discord-youtube-2.0.0/";
    static string Read(ZipArchive zip,string name){
        using var r=new StreamReader(zip.GetEntry(Prefix+name)!.Open());
        return r.ReadToEnd();
    }
#if YT_ALT12
    const string Candidate="general (ALT12).bat";
    const string Method="hostfakesplit:host=www.google.com:tcp_ts=-600000:ip_id=zero";
    internal const string Label="general · YouTube ALT12";
    const bool Alternative=true;
#else
    const string Candidate="general (ALT2).bat";
    const string Method="multisplit:pos=2:seqovl=652:seqovl_pattern=tls_google:ip_id=zero";
#if YT_ALT2
    internal const string Label="general · YouTube ALT2";
    const bool Alternative=true;
#else
    internal const string Label="general";
    const bool Alternative=false;
#endif
#endif
    static string Profile(ZipArchive zip,bool alternative=Alternative){
        var normal=Expand(zip,"general.bat");
        if(!alternative)return normal;
        var baseRules=normal.Split(" --new ");
        var candidate=Expand(zip,Candidate).Split(" --new ");
        const string prefix="--name=\"Youtube\" --filter-tcp=443 --hostlist=\"..\\lists\\list-google.txt\" --payload=tls_client_hello --lua-desync=";
        int i=Array.FindIndex(baseRules,x=>x.StartsWith(prefix,StringComparison.Ordinal));
        if(i<0||candidate.Length!=baseRules.Length||candidate[0]!=baseRules[0]||
           candidate[i]!=prefix+Method||candidate[i]==baseRules[i])throw new InvalidDataException();
        baseRules[i]=candidate[i];
        var result=string.Join(" --new ",baseRules);
#if YT_ALT12
        if(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result)))!=
            "9A2D4D41BF27DBFB4E393A86153D3FC45F41B038BD12F2A9D5A2B83C3BC746EB")
            throw new EngineException(Fault.Integrity);
#endif
        return result;
    }
#if FLOW_TESTS
    internal static bool Isolated(string path){
        using var file=Flowseal.LockFile(path,Flowseal.ZipHash);
        file.Position=0;
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        var original=Expand(zip,"general.bat");
        var changed=Profile(zip,true).Split(" --new ");
        var expected=Expand(zip,Candidate).Split(" --new ").Single(x=>x.StartsWith("--name=\"Youtube\" "));
        var delta=original.Split(" --new ").Zip(changed).Where(pair=>pair.First!=pair.Second).ToArray();
        return Profile(zip,false)==original&&delta.Length==1&&delta[0].Second==expected&&
            Profile(zip)==(Alternative?string.Join(" --new ",changed):original);
    }
#endif
    static string Expand(ZipArchive zip,string source){
        string service=Read(zip,"service.bat"),general=Read(zip,source);
        string Field(string pattern){
            var m=Regex.Matches(service,pattern,RegexOptions.Multiline);
            if(m.Count!=1)throw new InvalidDataException();
            return m[0].Groups[1].Value;
        }
        var actions=Field("^call :youtube_ws_mode ws-disorder \"([^\"]+)\"");
        var options=Field("^set \"YoutubeWSOptions=(--wf-[^\\r\\n]+)\"\\r?$");
        var ws=Field("^set \"YoutubeWSProfile=(--name=[^\\r\\n]+)\"\\r?$").Replace("%YoutubeWSActions%",actions);
        var cmd=Regex.Replace(general[general.IndexOf("--wf-tcp-out=",StringComparison.Ordinal)..],@"\^\s*\r?\n"," ");
        cmd=Regex.Replace(cmd,@"\s+"," ").Trim().Replace("%GameFilterTCP%","12").Replace("%GameFilterUDP%","12")
            .Replace("%YoutubeWSOptions%",options).Replace("%YoutubeWSProfile%",ws).Replace("%LISTS%",@"..\lists\").Replace("%LUA%",@"..\lua\");
        if(cmd.Contains('%')||cmd.Split("--name=").Length!=11||!cmd.Contains("--name=GooglevideoWS")||!cmd.Contains("--wf-udp-out="))throw new InvalidDataException();
        return cmd;
    }
    static Dictionary<string,ZipArchiveEntry> Payload(ZipArchive zip){
        var items=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in zip.Entries){
            if(!entry.FullName.StartsWith(Prefix,StringComparison.Ordinal))continue;
            var rel=entry.FullName[Prefix.Length..];
            if(Regex.IsMatch(rel,@"^(bin/[\w.-]+|lua/(blobs|zapret-lib|zapret-antidpi|wssize-compensate|wssize-retry)\.lua|lists/(list-general|list-google|list-exclude|ipset-all|ipset-exclude)\.txt)$")&&!rel.Contains(".."))
                items.Add(rel,entry);
        }
        if(items.Count!=41)throw new InvalidDataException();
        foreach(var (name,pin) in new Dictionary<string,string>{
            ["bin/WinDivert64.sys"]="8DA085332782708D8767BCACE5327A6EC7283C17CFB85E40B03CD2323A90DDC2",
            ["bin/winws2.exe"]="9F25492575FF7C3F9E0D6211DAAC85704C309A0CA695423F0276D9EBDE3156AA"}){
            using var stream=items[name].Open();
            if(Convert.ToHexString(SHA256.HashData(stream))!=pin)throw new InvalidDataException();
        }
        return items;
    }
    // Read-only classification. Never run, reuse or delete another session's files.
    internal static bool KnownLeftovers(string dir,string archive){
        using var file=Flowseal.LockFile(archive,Flowseal.ZipHash);
        file.Position=0;
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        var expected=Payload(zip);
        foreach(string folder in Directory.EnumerateFileSystemEntries(dir)){
            if(Path.GetFileName(folder) is not ("bin" or "lists" or "lua")||
               File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)||!Directory.Exists(folder))return false;
            foreach(string path in Directory.EnumerateFileSystemEntries(folder)){
                string key=Path.GetFileName(folder)+"/"+Path.GetFileName(path);
                if(!expected.Remove(key,out var entry)||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))return false;
                using var actual=File.OpenRead(path);
                if(actual.Length!=entry.Length)return false;
                using var original=entry.Open();
                if(!SHA256.HashData(actual).SequenceEqual(SHA256.HashData(original)))return false;
            }
        }
        return true;
    }
    public static int Verify(string path){
        using var file=Flowseal.LockFile(path,Flowseal.ZipHash);
        file.Position=0;
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        Profile(zip);
        return Payload(zip).Count;
    }
    internal static void ClearStage(string stage,HashSet<string> owned){
        if(!Directory.Exists(stage))return;
        if(!Regex.IsMatch(Path.GetFileName(stage),"^FlowDPI-Test-[a-f0-9]{32}$"))throw new IOException();
        void Check(string path){if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException();}
        Check(stage);
        var files=new List<string>();
        var dirs=Directory.GetFileSystemEntries(stage);
        foreach(var dir in dirs){
            Check(dir);
            if(Path.GetFileName(dir) is not ("bin" or "lists" or "lua")||!Directory.Exists(dir))throw new IOException();
            foreach(var file in Directory.GetFileSystemEntries(dir)){
                Check(file);
                if(!owned.Contains(file)||!File.Exists(file))throw new IOException();
                files.Add(file);
            }
        }
        foreach(var file in files)File.Delete(file);
        foreach(var dir in dirs)Directory.Delete(dir);
        Directory.Delete(stage);
    }
#if !FLOW_TESTS
    static void Unload(string path){
        for(int i=0;i<30;i++){
            var drivers=KitSystem.Drivers();
            if(drivers.Length==0)return;
            if(drivers.Length!=1||!string.Equals(drivers[0].Path,path,StringComparison.OrdinalIgnoreCase))throw new IOException();
            var d=drivers[0];
            if(d.State is "Running" or "Stopped"){
                var cmd=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe")){UseShellExecute=false,CreateNoWindow=true};
                cmd.ArgumentList.Add(d.State=="Running"?"stop":"delete");cmd.ArgumentList.Add(d.Name);
                using var sc=Process.Start(cmd)!;
                if(!sc.WaitForExit(2000))throw new IOException();
            }
            Thread.Sleep(250);
        }
        throw new IOException();
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectoryW(string path,nint security);
    public static int Run(string archive,string id,string owner,bool smart=false){
        if(!KitSystem.Admin||!Guid.TryParseExact(id,"N",out _)||!int.TryParse(owner,out int pid))return 2;
        using var parent=Process.GetProcessById(pid);
        if(parent.HasExited||!string.Equals(parent.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))return 2;
        EventWaitHandle Signal(string key)=>EventWaitHandle.OpenExisting(@"Local\FlowDPI-"+id+"-"+key);
        using var renew=smart?Signal("renew"):null;
        using var stop=Signal("stop");using var dirty=Signal("dirty");using var ready=Signal("ready");
        using var file=Flowseal.LockFile(archive,Flowseal.ZipHash);
        file.Position=0;
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        var payload=Payload(zip);string rules=Profile(zip);
        using var lease=new Mutex(false,@"Global\FlowDPI.StepErrrr.Flowseal.Worker",out bool unique);
        if(!unique)return 9;
        var host=KitSystem.Preflight(out int index);
        if(host!=Fault.None)return 64+(int)host;
        if(parent.HasExited||stop.WaitOne(0))return 3;
        var stage=Path.Combine(KitSystem.Root,"FlowDPI-Test-"+id);
        var bin=Path.Combine(stage,"bin");var driver=Path.Combine(bin,"WinDivert64.sys");
        var owned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Process? child=null;
        nint job=0;
        if(!CreateDirectoryW(stage,0))return 4;
        dirty.Set();
        try{
            foreach(string folder in new[]{"bin","lists","lua"})Directory.CreateDirectory(Path.Combine(stage,folder));
            foreach(var pair in payload){
                var path=Path.GetFullPath(Path.Combine(stage,pair.Key));owned.Add(path);
                pair.Value.ExtractToFile(path);
            }
            foreach(var name in new[]{"ipset-exclude-user","list-general-user","list-exclude-user"}){
                var path=Path.Combine(stage,"lists",name+".txt");owned.Add(path);
                using var output=new FileStream(path,FileMode.CreateNew);
                output.Write(Encoding.ASCII.GetBytes(name.StartsWith("ipset")?"203.0.113.113/32\r\n":"domain.example.abc\r\n"));
            }
            if(!BrowserRoute.Trusted(driver))return 5;
            var conflict=KitSystem.Occupancy(KitSystem.Count("winws2")+KitSystem.Count("winws")+KitSystem.Count("ciadpi"),KitSystem.Drivers(),false);
            if(conflict!=Fault.None)return 64+(int)conflict;
            if(stop.WaitOne(0)||parent.HasExited)return 3;
            var psi=new ProcessStartInfo(Path.Combine(bin,"winws2.exe")){
                WorkingDirectory=bin,UseShellExecute=false,CreateNoWindow=true,
                Arguments=$"--wf-raw-filter=\"ifIdx=={index} and !loopback\" "+rules};
            psi.Environment.Clear();
            foreach(string key in new[]{"ProgramData","SystemDrive","ComSpec"})
                psi.Environment[key]=Environment.GetEnvironmentVariable(key,EnvironmentVariableTarget.Machine);
            psi.Environment["windir"]=psi.Environment["SystemRoot"]=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            psi.Environment["PATH"]=Environment.SystemDirectory;
            psi.Environment["TEMP"]=psi.Environment["TMP"]=stage;
            job=ByeDpi.NewJob();
            child=Process.Start(psi)??throw new IOException();
            var clock=Stopwatch.StartNew();
            if(!ByeDpi.AssignProcessToJobObject(job,child.Handle)||child.WaitForExit(1200))return 6;
            bool OwnedDriver()=>KitSystem.Drivers() is [{State:"Running"} d]&&driver.Equals(d.Path,StringComparison.OrdinalIgnoreCase);
            if(!OwnedDriver()||child.HasExited)return 7;
            ready.Set();
            long nextCheck=Environment.TickCount64+3000;
            while(clock.Elapsed.TotalSeconds<300&&!parent.HasExited&&!stop.WaitOne(250)){
                if(child.HasExited)return 8;
                if(Environment.TickCount64>=nextCheck){
                    if(!OwnedDriver())return 7;
                    nextCheck=Environment.TickCount64+3000;
                }
                if(renew?.WaitOne(0)==true)clock.Restart();
            }
            return 0;
        }finally{
            ready.Reset();
            if(job!=0)ByeDpi.CloseHandle(job);
            if(child!=null){
                using(child){
                    if(!child.WaitForExit(1200)){child.Kill();if(!child.WaitForExit(4000))throw new IOException();}
                }
                Unload(driver);
            }
            for(int i=0;;i++){
                try{ClearStage(stage,owned);break;}
                catch(IOException) when(i<10){Thread.Sleep(250);}
            }
            dirty.Reset();
        }
    }
#endif
}
#endif
