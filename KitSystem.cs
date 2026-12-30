#if NATIVE_KIT
using System.Net.NetworkInformation;
using System.Security.Principal;
using Microsoft.Win32;
using System.Text;
namespace Flow;

static class KitSystem
{
    internal static readonly string Root=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    internal static bool Admin=>new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    static IEnumerable<dynamic> Query(string scope,string query){
        dynamic locator=Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator",true)!)!;
        dynamic service=locator.ConnectServer(".",scope);
        try{
            dynamic rows=service.ExecQuery(query);
            try{foreach(dynamic item in rows){
                try{yield return item;}finally{Marshal.FinalReleaseComObject(item);}
            }}finally{Marshal.FinalReleaseComObject(rows);}
        }finally{Marshal.FinalReleaseComObject(service);Marshal.FinalReleaseComObject(locator);}
    }
    static object? Value(dynamic row,string field)=>row.Properties_.Item(field).Value;
    public static bool Defender(){
        foreach(dynamic row in Query(@"root\Microsoft\Windows\Defender","SELECT AntivirusEnabled,RealTimeProtectionEnabled FROM MSFT_MpComputerStatus"))
            return (bool)Value(row,"AntivirusEnabled") && (bool)Value(row,"RealTimeProtectionEnabled");
        return false;
    }
    internal static string? Media(int type)=>(NetworkInterfaceType)type switch{
        NetworkInterfaceType.Ethernet=>"Ethernet",
        NetworkInterfaceType.Wireless80211=>"Wi-Fi",
        _=>null
    };
    public static bool Physical(out int index)=>Physical(out index,out _);
    public static bool Physical(out int index,out string detail){
        index=0;
        var active=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();
        detail="Обнаружен VPN или туннель";
        if(active.Any(n=>LinkCheck.Tunnel(n.NetworkInterfaceType,n.Description))||Count("incy")!=0)return false;
        detail="Обнаружен системный прокси или прокси в переменных среды";
        if(Proxy())return false;
        string? media=null;
        foreach(dynamic row in Query(@"root\StandardCimv2","SELECT InterfaceIndex,InterfaceType,InterfaceOperationalStatus,HardwareInterface FROM MSFT_NetAdapter")){
            if(!Convert.ToBoolean(Value(row,"HardwareInterface"))||Convert.ToInt32(Value(row,"InterfaceOperationalStatus"))!=1)continue;
            detail="Несколько активных физических адаптеров. Для теста нужен один";
            if(index!=0)return false;
            media=Media(Convert.ToInt32(Value(row,"InterfaceType")));
            detail="Для проверки нужен Wi-Fi или Ethernet";
            if(media==null)return false;
            index=Convert.ToInt32(Value(row,"InterfaceIndex"));
        }
        int nic=index;
        detail="Нет активного Wi-Fi или Ethernet с IPv4";
        if(nic==0||!active.Any(n=>n.Supports(NetworkInterfaceComponent.IPv4)&&n.GetIPProperties().GetIPv4Properties().Index==nic))return false;
        bool v4=false;
        detail="Маршрут по умолчанию не совпадает с адаптером или найден разделённый маршрут VPN";
        foreach(dynamic row in Query(@"root\StandardCimv2","SELECT InterfaceIndex,DestinationPrefix FROM MSFT_NetRoute")){
            string prefix=Convert.ToString(Value(row,"DestinationPrefix"));
            if(prefix.EndsWith("/1"))return false;
            if(!prefix.EndsWith("/0"))continue;
            if(Convert.ToInt32(Value(row,"InterfaceIndex"))!=nic)return false;
            v4|=prefix=="0.0.0.0/0";
        }
        if(!v4)return false;
        detail=media+" · интерфейс "+nic+" · локальный маршрут IPv4";
        return true;
    }
    public static bool Proxy(){
        using var settings=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
        return (settings?.GetValue("ProxyEnable") is int p && p!=0)||
            !string.IsNullOrWhiteSpace(settings?.GetValue("AutoConfigURL") as string)||
            new[]{"HTTP_PROXY","HTTPS_PROXY","ALL_PROXY"}.Any(k=>!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(k)));
    }
    public static string Fingerprint(){
        var values=new List<string>();
        foreach(dynamic row in Query(@"root\StandardCimv2","SELECT InterfaceIndex,DestinationPrefix,NextHop,RouteMetric FROM MSFT_NetRoute")){
            string prefix=Convert.ToString(Value(row,"DestinationPrefix"));
            if(prefix.EndsWith("/0")||prefix.EndsWith("/1"))values.Add($"{prefix}|{Value(row,"InterfaceIndex")}|{Value(row,"NextHop")}|{Value(row,"RouteMetric")}");
        }
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up))
            values.Add(n.Id+string.Join(",",n.GetIPProperties().DnsAddresses.Select(a=>a.ToString())));
        values.Add(Proxy().ToString());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(";",values.Order()))));
    }
    public static int Count(string name){
        var items=Process.GetProcessesByName(name);
        foreach(var item in items)item.Dispose();
        return items.Length;
    }
    internal static bool InactiveStage(string dir,string? archive=null){
        const string prefix="FlowDPI-Test-";
        string name=Path.GetFileName(dir);
        if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||!Guid.TryParseExact(name[prefix.Length..],"N",out _))return false;
        try{
            if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))return false;
            foreach(var key in new[]{"ready","dirty","stop","renew"}){
                if(EventWaitHandle.TryOpenExisting(@"Local\FlowDPI-"+name[prefix.Length..]+"-"+key,out var signal)){
                    signal.Dispose();return false;
                }
            }
            return !Directory.EnumerateFileSystemEntries(dir).Any()||KitWorker.KnownLeftovers(dir,archive??Flowseal.PackagePath);
        }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException){return false;}
    }
    internal static IEnumerable<string> Stages()=>Directory.EnumerateDirectories(Root,"FlowDPI-Test-*");
    public static bool Staged()=>Stages().Any(dir=>!InactiveStage(dir));
    public static (string Name,string Path,string State)[] Drivers(){
        var result=new List<(string,string,string)>();
        foreach(dynamic row in Query(@"root\cimv2","SELECT Name,PathName,State FROM Win32_SystemDriver WHERE Name LIKE 'WinDivert%'")){
            string path=Convert.ToString(Value(row,"PathName"))??"";
            path=path.Trim('"');
            if(path.StartsWith(@"\??\"))path=path[4..];
            result.Add((Convert.ToString(Value(row,"Name")),path,Convert.ToString(Value(row,"State"))));
        }
        return result.ToArray();
    }
    public static object Sockets(){
        var procs=new Dictionary<int,string>();
        foreach(var name in new[]{"FlowDPI","winws2","ciadpi","Discord","chrome","msedge"})
            foreach(var p in Process.GetProcessesByName(name)){using(p)procs[p.Id]=name;}
        var rows=procs.ToDictionary(p=>p.Key,p=>new int[4]);
        var local=new Dictionary<string,SocketPath>();
        foreach(dynamic row in Query(@"root\StandardCimv2","SELECT LocalAddress,OwningProcess FROM MSFT_NetTCPConnection WHERE State=5")){
            if(!rows.TryGetValue(Convert.ToInt32(Value(row,"OwningProcess")),out int[]? counts))continue;
            string addr=Convert.ToString(Value(row,"LocalAddress"));
            if(!local.TryGetValue(addr,out SocketPath route))
                local[addr]=route=System.Net.IPAddress.TryParse(addr,out var ip)?LinkCheck.PathFor(ip):SocketPath.Unknown;
            if(route!=SocketPath.Loopback)counts![route==SocketPath.Tunnel?0:route==SocketPath.Other?1:2]++;
        }
        foreach(dynamic row in Query(@"root\StandardCimv2","SELECT OwningProcess FROM MSFT_NetUDPEndpoint")){
            if(rows.TryGetValue(Convert.ToInt32(Value(row,"OwningProcess")),out int[]? counts))counts![3]++;
        }
        return rows.Select(p=>new{pid=p.Key,app=procs[p.Key],tunnelTcp=p.Value[0],otherTcp=p.Value[1],unknownTcp=p.Value[2],udpBinds=p.Value[3]}).ToArray();
    }
    internal static Fault Occupancy(int processes,(string Name,string Path,string State)[] drivers,bool staged){
        if(drivers is [{State:"Running"} d]&&processes>0&&
           d.Path.StartsWith(Root+@"\FlowDPI-Test-",StringComparison.OrdinalIgnoreCase)&&
           d.Path.EndsWith(@"\bin\WinDivert64.sys",StringComparison.OrdinalIgnoreCase)&&KitConsole.Ready(d.Path))return Fault.Busy;
        if(drivers.Length!=0)return drivers.All(d=>d.State=="Stopped")?Fault.StaleDriver:Fault.OtherDriver;
        if(processes!=0)return Fault.FilterProcess;
        return staged?Fault.OldStage:Fault.None;
    }
    internal static Fault Occupancy(){
        var known=Occupancy(Count("ciadpi")+Count("winws2")+Count("winws"),Drivers(),false);
        return known!=Fault.None?known:Staged()?Fault.OldStage:Fault.None;
    }
    public static bool Free()=>Occupancy()==Fault.None;
    internal static Fault Preflight(out int index){
        index=0;
        if(LinkCheck.State()==TunnelState.Detected||Count("incy")!=0)return Fault.Tunnel;
        if(!Physical(out index))return Fault.Route;
        if(!Defender())return Fault.Protection;
        return Occupancy();
    }
}
#endif
