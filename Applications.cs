namespace Flow;

enum BrowserId { Edge, Chrome }
enum RoutingMode { Removed, Disabled, Enabled }
record ClientProfile(BrowserId Id,RoutingMode Mode);

static class Applications
{
    public static string PathFor(BrowserId id){
        string relative=id switch{
            BrowserId.Edge=>@"Microsoft\Edge\Application\msedge.exe",
            BrowserId.Chrome=>@"Google\Chrome\Application\chrome.exe",
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        var roots=new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles};
        var paths=roots.Select(r=>Path.Combine(Environment.GetFolderPath(r),relative)).ToArray();
        return paths.FirstOrDefault(File.Exists)??paths[0];
    }
    public static BrowserId? Identify(string file){
        foreach(var id in Enum.GetValues<BrowserId>())
            if(string.Equals(PathFor(id),file,StringComparison.OrdinalIgnoreCase)&&File.Exists(file))return id;
        return null;
    }
    public static bool Valid(List<ClientProfile>? clients)=>clients is {Count:<=2} &&
        clients.All(c=>c!=null&&Enum.IsDefined(c.Id)&&Enum.IsDefined(c.Mode))&&clients.Select(c=>c.Id).Distinct().Count()==clients.Count;

    public static RoutingMode Mode(Memory prefs,BrowserId id)=>prefs.Clients.FirstOrDefault(c=>c.Id==id)?.Mode??
        (id==BrowserId.Edge?RoutingMode.Enabled:RoutingMode.Disabled);
    public static void Set(Memory prefs,BrowserId id,RoutingMode mode){
        if(!Enum.IsDefined(id)||!Enum.IsDefined(mode))throw new ArgumentOutOfRangeException();
        if(mode!=RoutingMode.Enabled&&prefs.PowerBrowser==id)prefs.PowerBrowser=null;
        prefs.Clients.RemoveAll(x=>x.Id==id);
        prefs.Clients.Add(new(id,mode));
    }
}
