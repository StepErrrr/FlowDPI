using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Buffers.Binary;
namespace Flow;

record ProxyEndpoint(string Host,int Port){
    public bool Valid=>Host is "127.0.0.1" or "127.0.0.2" && Port is >=1024 and <=65535;
    public IPEndPoint Address=>Valid?new(IPAddress.Parse(Host),Port):throw new EngineException(Fault.Arguments);
    public override string ToString()=>$"{Host}:{Port}";
    public bool Available(){
        using var s=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp){ExclusiveAddressUse=true};
        try{s.Bind(Address);return true;}catch(SocketException){return false;}
    }
}

sealed class SocksRoute(ProxyEndpoint endpoint):IWebProxy{
    readonly Uri address=new("socks5://"+endpoint.Address);
    public ICredentials? Credentials{get=>null;set=>throw new NotSupportedException();}
    public Uri GetProxy(Uri destination)=>address;
    public bool IsBypassed(Uri host)=>false;
}

// No shell, service or system proxy changes. One managed child per instance.
sealed class ByeDpi: IEngine
{
    internal const string Pin="08AFE6468FC88DFB10E7B5EF1933F9478C496257111EC3C706283531D16BB122";
    const string Name="ciadpi.exe";
    static string Folder=>Path.Combine(AppContext.BaseDirectory,"engine");
    static string FileName=>Path.Combine(Folder,Name);
    public const string Id="byedpi-0.17.3";
    public Capabilities Capabilities { get; }=new(Id,3,["standard","compact8","record-sni","record-first"],false,true);
    public ProxyEndpoint Endpoint{get;private set;}=new("127.0.0.1",1080);
    public event Action? Lost;
    readonly object gate=new();
    Process? child;
    FileStream? held;
    nint job;
    volatile bool ready;
    volatile Fault lastFault;
    public int? Pid=>child?.Id;
    public Fault LastFault=>lastFault;
    public int? LastExitCode{get;private set;}
    public void Configure(ProxyEndpoint endpoint){
        if(!endpoint.Valid)throw new EngineException(Fault.Arguments);
        if(held!=null||child!=null)throw new EngineException(Fault.Conflict);
        Endpoint=endpoint;
    }
    internal static bool VersionOk(string text)=>text.Trim()=="17.3";
    internal static Fault Inspect(string path){
        try{
            if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,17763)||RuntimeInformation.OSArchitecture!=Architecture.X64)return Fault.Unsupported;
            var folder=new DirectoryInfo(path);
            if(!folder.Exists)return Fault.Missing;
            if(folder.Attributes.HasFlag(FileAttributes.ReparsePoint))return Fault.Integrity;
            var file=new FileInfo(Path.Combine(path,Name));
            if(!file.Exists)return Fault.Missing;
            if(file.Attributes.HasFlag(FileAttributes.ReparsePoint)||file.Length!=104960||folder.EnumerateFileSystemInfos().Count()!=1)return Fault.Integrity;
            using var stream=file.OpenRead();
            return Convert.ToHexString(SHA256.HashData(stream))==Pin?Fault.None:Fault.Integrity;
        }catch(UnauthorizedAccessException){return Fault.Permissions;}catch(IOException){return Fault.Integrity;}
    }
    public Fault Detect()=>Inspect(Folder);
    public Fault Validate(Plan p)=>Capabilities.Supports(p)&&Endpoint.Valid?Fault.None:Fault.Arguments;
    public AdapterReport Diagnostics()=>new(Detect(),null,false);
    public bool Healthy()=>ready && child is {HasExited:false} proc && OwnsPort(proc.Id,Endpoint);
    // MIB_TCPTABLE_OWNER_PID, IPv4 listeners. Refuse ambiguous ownership.
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(nint buffer,ref int length,bool sort,int family,int table,uint reserved);
    static bool OwnsPort(int pid,ProxyEndpoint endpoint){
        int length=0;
        GetExtendedTcpTable(0,ref length,false,2,3,0);
        if(length<4||length>16*1024*1024)return false;
        var ptr=Marshal.AllocHGlobal(length);
        try{
            if(GetExtendedTcpTable(ptr,ref length,false,2,3,0)!=0)return false;
            int n=Marshal.ReadInt32(ptr),found=0;
            if(n>(length-4)/24)return false;
            int addr=BitConverter.ToInt32(endpoint.Address.Address.GetAddressBytes());
            for(int i=0;i<n;i++){
                var row=ptr+4+i*24;
                int ip=Marshal.ReadInt32(row,4);
                int port=BinaryPrimitives.ReverseEndianness((ushort)Marshal.ReadInt16(row,8));
                int owner=Marshal.ReadInt32(row,20);
                if(owner==pid&&(ip!=addr||port!=endpoint.Port))return false;
                if(port==endpoint.Port&&(ip==addr||ip==0)){
                    if(owner!=pid||ip!=addr)return false;
                    found++;
                }
            }
            return found==1;
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    internal static int? PeerPid(IPEndPoint source,IPEndPoint destination)=>FindSocket(source,destination,null,out _);
    internal static IPAddress? Outbound(int pid,IPEndPoint destination){
        FindSocket(null,destination,pid,out var address);
        return address;
    }
    static int? FindSocket(IPEndPoint? source,IPEndPoint destination,int? owner,out IPAddress? address){
        address=null;
        int size=0;
        GetExtendedTcpTable(0,ref size,false,2,5,0);
        if(size<4||size>16*1024*1024)return null;
        var ptr=Marshal.AllocHGlobal(size);
        try{
            if(GetExtendedTcpTable(ptr,ref size,false,2,5,0)!=0)return null;
            int n=Marshal.ReadInt32(ptr);
            if(n>(size-4)/24)return null;
            bool Match(nint row,IPEndPoint point)=>
                Marshal.ReadInt32(row)==BitConverter.ToInt32(point.Address.GetAddressBytes()) &&
                BinaryPrimitives.ReverseEndianness((ushort)Marshal.ReadInt16(row,4))==point.Port;
            for(int i=0;i<n;i++){
                var row=ptr+4+i*24;
                if(Marshal.ReadInt32(row)!=5||!Match(row+12,destination))continue;
                int pid=Marshal.ReadInt32(row,20);
                if(source!=null&&Match(row+4,source))return pid;
                if(owner!=pid)continue;
                if(address!=null){address=null;return null;}
                address=new IPAddress((uint)Marshal.ReadInt32(row,4));
            }
            return null;
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    [DllImport("kernel32.dll")]static extern nint CreateJobObjectW(nint attrs,nint name);
    [DllImport("kernel32.dll")]static extern bool SetInformationJobObject(nint handle,int kind,nint data,uint length);
    [DllImport("kernel32.dll")]internal static extern bool AssignProcessToJobObject(nint handle,nint process);
    [DllImport("kernel32.dll")]internal static extern bool CloseHandle(nint handle);
    internal static nint NewJob(){
        var handle=CreateJobObjectW(0,0);
        var data=Marshal.AllocHGlobal(144);
        try{
            Marshal.Copy(new byte[144],0,data,144);Marshal.WriteInt32(data,16,0x2000);
            if(handle==0||!SetInformationJobObject(handle,9,data,144))throw new EngineException(Fault.Worker);
            return handle;
        }catch{if(handle!=0)CloseHandle(handle);throw;}
        finally{Marshal.FreeHGlobal(data);}
    }
    static ProcessStartInfo Command(params string[] args){
        var info=new ProcessStartInfo(FileName){WorkingDirectory=Folder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        info.Environment.Clear();
        info.Environment["SystemRoot"]=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        info.Environment["PATH"]=Environment.SystemDirectory;
        foreach(var arg in args)info.ArgumentList.Add(arg);
        return info;
    }
    public async Task Initialize(Plan p,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        lock(gate){
            if(held!=null||child!=null)throw new EngineException(Fault.Conflict);
            lastFault=Fault.None;LastExitCode=null;
            var f=Validate(p);if(f==Fault.None)f=Detect();
            if(f!=Fault.None)throw new EngineException(f);
            if(!Endpoint.Available())throw new EngineException(Fault.Port);
            held=new FileStream(FileName,FileMode.Open,FileAccess.Read,FileShare.Read);
        }
        try{
            if(Convert.ToHexString(SHA256.HashData(held))!=Pin)throw new EngineException(Fault.Integrity);
            using var version=Process.Start(Command("--version"))??throw new EngineException(Fault.Worker);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(3000);
            try{
                var text=await version.StandardOutput.ReadToEndAsync(timeout.Token);
                await version.WaitForExitAsync(timeout.Token);
                if(version.ExitCode!=0||!VersionOk(text))throw new EngineException(Fault.Version);
            }finally{if(!version.HasExited){version.Kill();await version.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));}}
        }catch(OperationCanceledException) when(!cancel.IsCancellationRequested){await Cleanup();throw new EngineException(Fault.Timeout);}
        catch{await Cleanup();throw;}
    }
    public async Task Start(Plan p,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        if(Validate(p)!=Fault.None||held==null)throw new EngineException(Fault.Arguments);
        if(child!=null)throw new EngineException(Fault.Conflict);
        if(!Endpoint.Available())throw new EngineException(Fault.Port);
        try{
            job=NewJob();
            var cmd=Command("--ip",Endpoint.Host,"--port",Endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),"--no-udp","--max-conn",p.Profile=="compact8"?"64":"256","--buf-size",p.Profile=="compact8"?"8192":"16384");
            if(p.Profile is "record-sni" or "record-first"){
                cmd.ArgumentList.Add("--tlsrec");
                cmd.ArgumentList.Add(p.Profile=="record-sni"?"1+s":"1");
            }
            var proc=new Process{StartInfo=cmd};
            proc.ErrorDataReceived+=(_,line)=>{if(line.Data?.Contains("bind",StringComparison.OrdinalIgnoreCase)==true)lastFault=Fault.Port;};
            proc.OutputDataReceived+=(_,_)=>{};
            if(!proc.Start())throw new EngineException(Fault.Worker);
            child=proc;
            if(!AssignProcessToJobObject(job,proc.Handle))throw new EngineException(Fault.Worker);
            proc.Exited+=(_,_)=>{
                lock(gate){
                    if(!ready||child!=proc)return;
                    ready=false;lastFault=Fault.Exited;LastExitCode=proc.ExitCode;
                }
                Lost?.Invoke();
            };
            proc.EnableRaisingEvents=true;proc.BeginErrorReadLine();proc.BeginOutputReadLine();
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(5000);
            while(!limit.IsCancellationRequested){
                if(proc.HasExited){LastExitCode=proc.ExitCode;throw new EngineException(lastFault==Fault.Port?Fault.Port:Fault.Exited);}
                if(OwnsPort(proc.Id,Endpoint)){
                    await Greet(Endpoint,limit.Token);
                    lock(gate){
                        if(proc.HasExited||!OwnsPort(proc.Id,Endpoint))throw new EngineException(Fault.Exited);
                        ready=true;
                    }
                    return;
                }
                await Task.Delay(45,limit.Token);
            }
            limit.Token.ThrowIfCancellationRequested();
        }catch(OperationCanceledException) when(!cancel.IsCancellationRequested){await Cleanup();throw new EngineException(Fault.Timeout);}
        catch{await Cleanup();throw;}
    }
    internal static async Task Greet(ProxyEndpoint ep,CancellationToken token){
        using var client=new TcpClient(AddressFamily.InterNetwork);
        await client.ConnectAsync(ep.Address,token);
        var stream=client.GetStream();
        await stream.WriteAsync(new byte[]{5,1,0},token);
        byte[] response=new byte[2];await stream.ReadExactlyAsync(response,token);
        if(response[0]!=5||response[1]!=0)throw new EngineException(Fault.Handshake);
    }
    public async Task<Sample> Measure(Func<CancellationToken,Task<Sample>> direct,CancellationToken t){
        if(!Healthy())throw new EngineException(Fault.Exited);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(t);
        limit.CancelAfter(2000);
        try{await Greet(Endpoint,limit.Token);}
        catch(Exception e) when(!t.IsCancellationRequested&&e is SocketException or IOException or OperationCanceledException){
            throw new EngineException(Fault.Handshake);
        }
        var result=await Probes.Routed(new SocksRoute(Endpoint),t);
        if(!Healthy())throw new EngineException(Fault.Exited);
        return result;
    }
    public async Task Stop(){
        lock(gate){ready=false;}
        var p=child;
        try{
            if(p!=null&&!p.HasExited){
                if(job!=0){CloseHandle(job);job=0;}
                if(!p.HasExited){try{p.Kill();}catch(InvalidOperationException){}}
                await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
            }
        }finally{if(job!=0){CloseHandle(job);job=0;}}
        if(p!=null){
            if(!p.HasExited||OwnsPort(p.Id,Endpoint))throw new EngineException(Fault.Cleanup);
            p.Dispose();child=null;
        }
    }
    public async Task Cleanup(){
        try{await Stop();}
        finally{held?.Dispose();held=null;}
    }
}
