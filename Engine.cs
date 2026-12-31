using System.Security.AccessControl;
using System.Security.Principal;
namespace Flow;

enum Fault { None, Quarantined, Port, Handshake, Unsupported, Missing, DriverMissing, Integrity, Permissions, Conflict, Version, Arguments, Driver, Timeout, Exited, Cleanup, Worker,
    Tunnel, Route, Protection, FilterProcess, OtherDriver, StaleDriver, OldStage, Busy, ApprovalCancelled, ElevatedUI, NetworkChanged, Download }
class EngineException(Fault kind) : IOException(kind.ToString()) { public Fault Kind => kind; }

class Engine : IEngine
{
    static readonly Dictionary<string, string> Pins = new()
    {
        ["winws.exe"] = "A14BFF1DF6234EA555D2E0C61B589F0707C0B12D6C9B7EECCDA76012154996E8",
        ["WinDivert.dll"] = "C1E060EE19444A259B2162F8AF0F3FE8C4428A1C6F694DCE20DE194AC8D7D9A2",
        ["WinDivert64.sys"] = "8DA085332782708D8767BCACE5327A6EC7283C17CFB85E40B03CD2323A90DDC2",
        ["cygwin1.dll"] = "103104A52E5293CE418944725DF19E2BF81AD9269B9A120D71D39028E821499B"
    };
    static bool Protected(FileSystemInfo item)
    {
        if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        FileSystemSecurity acl = item is DirectoryInfo dir ? dir.GetAccessControl() : ((FileInfo)item).GetAccessControl();
        bool Trusted(IdentityReference? sid) => sid?.Value is "S-1-5-18" or "S-1-5-32-544" or "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
        if (!Trusted(acl.GetOwner(typeof(SecurityIdentifier)))) return false;
        const FileSystemRights writes = FileSystemRights.Write | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            if (rule.AccessControlType == AccessControlType.Allow && (rule.FileSystemRights & writes) != 0 && !Trusted(rule.IdentityReference)) return false;
        return true;
    }
    internal static bool Matches(string name, Stream stream) =>
        Pins.TryGetValue(name, out var expected) && Convert.ToHexString(SHA256.HashData(stream)) == expected;

    public Capabilities Capabilities { get; } = new("zapret-v72.13", 3, ["Split", "Reverse"], true);
    public Fault Detect() => Fault.Quarantined;
    public Fault Validate(Plan p) => Capabilities.Supports(p) ? Detect() : Fault.Arguments;
    public Task Initialize(Plan p, CancellationToken t)
    {
        t.ThrowIfCancellationRequested(); throw new EngineException(Validate(p));
    }
    public Task Start(Plan p, CancellationToken t) => Initialize(p, t);
    public Task<Sample> Measure(Func<CancellationToken, Task<Sample>> direct, CancellationToken t)
        => Task.FromException<Sample>(new EngineException(Fault.Quarantined));
    public bool Healthy() => false;
    public AdapterReport Diagnostics() => new(Detect(), Registered(), Conflict());
    public Task Stop() => Task.CompletedTask;
    public Task Cleanup() => Task.CompletedTask;
    public static bool? Registered()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WinDivert");
            return k != null;
        }
        catch { return null; }
    }
    internal static Fault Inspect(string path)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) || RuntimeInformation.OSArchitecture != Architecture.X64 || !Environment.Is64BitProcess) return Fault.Unsupported;
        try
        {
            if (!Directory.Exists(path)) return Fault.Missing;
            foreach (string name in Pins.Keys)
                if (!File.Exists(Path.Combine(path, name))) return name.StartsWith("WinDivert") ? Fault.DriverMissing : Fault.Missing;
            if (Directory.GetFileSystemEntries(path).Length != Pins.Count) return Fault.Integrity;
            if (!Protected(new DirectoryInfo(path))) return Fault.Permissions;
            foreach (string name in Pins.Keys)
            {
                var item = new FileInfo(Path.Combine(path, name));
                if (!Protected(item)) return Fault.Permissions;
                using var f = item.OpenRead();
                if (!Matches(name, f)) return Fault.Integrity;
            }
            return Fault.None;
        }
        catch (UnauthorizedAccessException) { return Fault.Permissions; }
        catch { return Fault.Integrity; }
    }
    public static string Args(Mode mode, int mask)
    {
        string technique = mode switch { Mode.Split => "multisplit", Mode.Reverse => "multidisorder", _ => throw new ArgumentException() };
        if (mask is < 1 or > 3) throw new ArgumentException();
        var hosts = new List<string>();
        if ((mask & 1) > 0) hosts.Add("discord.com,discord.gg");
        if ((mask & 2) > 0) hosts.Add("youtube.com,ytimg.com,googlevideo.com");
        return $"--wf-tcp=443 --filter-tcp=443 --hostlist-domains={string.Join(",", hosts)} --dpi-desync={technique} --dpi-desync-split-pos=1";
    }

    public static bool Conflict()
    {
        foreach (var name in new[] { "winws", "winws2", "goodbyedpi" })
        {
            var procs = Process.GetProcessesByName(name);
            foreach (var proc in procs) proc.Dispose();
            if (procs.Length != 0) return true;
        }
        return false;
    }

#if FLOW_TESTS
    [DllImport("kernel32.dll")] static extern nint CreateJobObjectW(nint a, nint b);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(nint job, int info, nint data, uint size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(nint job, nint process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);

    // Place this dedicated broker in its own job before native process creation.
    // The sole, non-inheritable handle lives until broker exit, including on a crash.
    internal static bool OwnJob()
    {
        var job = CreateJobObjectW(0, 0);
        if (job == 0) return false;
        var data = Marshal.AllocHGlobal(144);
        try
        {
            Marshal.Copy(new byte[144], 0, data, 144); Marshal.WriteInt32(data, 16, 0x2000);
            using var self = Process.GetCurrentProcess();
            if (SetInformationJobObject(job, 9, data, 144) && AssignProcessToJobObject(job, self.Handle)) return true;
            CloseHandle(job); return false;
        }
        finally { Marshal.FreeHGlobal(data); }
    }
    internal static bool End(Process child)
    {
        try { if (!child.HasExited) child.Kill(); return child.WaitForExit(3000); }
        catch { return child.HasExited; }
    }

#endif
}
