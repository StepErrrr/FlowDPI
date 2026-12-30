using System.Net;
using System.Security.Cryptography.X509Certificates;
namespace Flow;

// Socket ownership is local evidence only. A UDP bind does not establish a voice call.
readonly record struct DiscordEvidence(int Tunnel,int Other,int Unknown,int Udp)
{
    internal DiscordEvidence Add(SocketPath path)=>path switch{
        SocketPath.Tunnel=>this with{Tunnel=Tunnel+1},
        SocketPath.Other=>this with{Other=Other+1},
        SocketPath.Loopback=>this,
        _=>this with{Unknown=Unknown+1}
    };
}
static class DiscordTrial
{
    static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Discord");
    static bool Official(string exe)
    {
        if(!string.Equals(Path.GetFileName(exe),"Discord.exe",StringComparison.OrdinalIgnoreCase)||
           !string.Equals(Path.GetDirectoryName(Path.GetDirectoryName(exe)),Root,StringComparison.OrdinalIgnoreCase)||
           !Version.TryParse(Path.GetFileName(Path.GetDirectoryName(exe))?.Replace("app-",""),out _)||
           File.GetAttributes(exe).HasFlag(FileAttributes.ReparsePoint)||
           File.GetAttributes(Path.GetDirectoryName(exe)!).HasFlag(FileAttributes.ReparsePoint)||
           !BrowserRoute.Trusted(exe))return false;
#pragma warning disable SYSLIB0057
        using var cert=X509Certificate.CreateFromSignedFile(exe);
#pragma warning restore SYSLIB0057
        return cert.Subject.StartsWith("CN=Discord Inc.,",StringComparison.Ordinal);
    }
    public static void Launch(Flowseal trial)
    {
        if(!trial.Healthy())throw new EngineException(Fault.DriverMissing);
        var running=Process.GetProcessesByName("Discord");
        foreach(var p in running)p.Dispose();
        if(running.Length>0)return;
        var folder=new DirectoryInfo(Root).EnumerateDirectories("app-*")
            .Where(d=>Version.TryParse(d.Name[4..],out _)&&File.Exists(Path.Combine(d.FullName,"Discord.exe")))
            .OrderByDescending(d=>Version.Parse(d.Name[4..])).FirstOrDefault()??throw new FileNotFoundException();
        var exe=Path.Combine(folder.FullName,"Discord.exe");
        using var locked=File.OpenRead(exe);
        if(!Official(exe)||!trial.Healthy())throw new EngineException(Fault.Integrity);
        // Keep Discord's own networking and UDP. The driver covers updater and child traffic.
        using var app=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=folder.FullName})
            ?? throw new EngineException(Fault.Exited);
    }

    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(nint buffer,ref int size,bool sort,int family,int table,int reserved);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedUdpTable(nint buffer,ref int size,bool sort,int family,int table,int reserved);
    public static DiscordEvidence Inspect()
    {
        HashSet<int> ids=[];
        Dictionary<string,bool> verified=new(StringComparer.OrdinalIgnoreCase);
        foreach(var process in Process.GetProcessesByName("Discord")){
            using(process){
                if(process.MainModule?.FileName is not string path)continue;
                if(!verified.TryGetValue(path,out var valid))verified[path]=valid=Official(path);
                if(valid)ids.Add(process.Id);
            }
        }
        if(ids.Count==0)throw new FileNotFoundException();
        DiscordEvidence result=new();
        foreach(bool udp in new[]{false,true})
        foreach(bool v6 in new[]{false,true}){
            int family=v6?23:2,size=0,stride=udp?(v6?28:12):(v6?56:24);
            uint Query(nint p)=>udp?GetExtendedUdpTable(p,ref size,false,family,1,0):GetExtendedTcpTable(p,ref size,false,family,5,0);
            Query(0);
            if(size is <4 or >16777216)throw new IOException();
            var ptr=Marshal.AllocHGlobal(size);
            try{
                if(Query(ptr)!=0)throw new IOException();
                int count=Marshal.ReadInt32(ptr);
                if(count<0||count>(size-4)/stride)throw new IOException();
                for(int i=0;i<count;i++){
                    var row=ptr+4+i*stride;
                    if(!ids.Contains(Marshal.ReadInt32(row,stride-4)))continue;
                    if(udp){result=result with{Udp=result.Udp+1};continue;}
                    if(Marshal.ReadInt32(row,v6?48:0)!=5)continue;
                    var ip=new byte[v6?16:4];
                    Marshal.Copy(row+(v6?0:4),ip,0,ip.Length);
                    result=result.Add(LinkCheck.PathFor(new IPAddress(ip)));
                }
            }finally{Marshal.FreeHGlobal(ptr);}
        }
        return result;
    }
}
