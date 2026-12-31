using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Flow;

class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        long startup=Environment.TickCount64;
        try
        {
#if NATIVE_KIT && !FLOW_TESTS
            if(args is ["--kit"])return KitConsole.Run();
            if(args is ["--kit-check"])return KitConsole.Run(true);
            if(args is ["--flowseal-session",var zip,var session,var parent])return KitWorker.Run(zip,session,parent);
#if YT_ALT12
            if(args is ["--flowseal-smart",var archive,var id,var ownerId])return KitWorker.Run(archive,id,ownerId,true);
#endif
#endif
            if (args.FirstOrDefault() == "--worker") return (int)Fault.Quarantined;
#if FLOW_TESTS
            if (args.FirstOrDefault() == "--test") return Tests.Run(args).GetAwaiter().GetResult();
            if(args.Length!=2||args[0] is not ("--bench" or "--smoke" or "--gallery"))return 2;
            if(args[0]!="--gallery")Lab.Start().GetAwaiter().GetResult();
#endif
            using var unique = new Mutex(true, @"Local\FlowDPI.StepErrrr", out bool owner);
            if (!owner) return 1;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StepErrrr", "FlowDPI-Living-Preview");
#if FLOW_TESTS
            if (args.Length == 2 && (args[0] is "--smoke" or "--bench" or "--gallery")) dir = Path.GetFullPath(args[1]);
#endif
            Directory.CreateDirectory(dir);
            HealthTiming.FilePath=Path.Combine(dir,"health.log");
            var db = new Store(Path.Combine(dir, "profiles.db"));
            var memory=db.Load();
            var initialNetwork=Task.Run(()=>{
                try{return memory.Network();}
                catch(System.Net.NetworkInformation.NetworkInformationException){return "";}
            });
            var app = new Application();
            var shell = new Shell(db,memory,new IEngine[] { new Engine(),new ByeDpi() },initialNetwork);
            void FirstFrame(object? sender,EventArgs e){
                shell.ContentRendered-=FirstFrame;
                HealthTiming.Record("ui.ready",startup);
            }
            shell.ContentRendered+=FirstFrame;
#if NATIVE_KIT && !FLOW_TESTS
            if(args is ["--kit-app"])shell.OpenKit();
#endif
#if FLOW_TESTS
            if (args.Length == 2 && (args[0] is "--smoke" or "--bench" or "--gallery")) shell.ContentRendered += (_, _) => {if(args[0]=="--bench")shell.Bench();else if(args[0]=="--gallery")shell.Gallery(dir);else shell.Smoke(dir);};
#endif
            int result = app.Run(shell);
#if FLOW_TESTS
            if(args[0]!="--gallery")Lab.Stop().GetAwaiter().GetResult();
#endif
            if(result==0&&shell.PendingInstall!=null){
                unique.ReleaseMutex();
                unique.Dispose();
                return shell.InstallPending();
            }
            return result;
        }
        catch (Exception e)
        {
#if FLOW_TESTS
            Console.Error.WriteLine(e.GetType().Name+" "+e.InnerException?.GetType().Name+" "+e.TargetSite?.Name);
            Console.Error.WriteLine(string.Join(" ",new StackTrace(e,true).GetFrames().Where(f=>f.GetFileLineNumber()>0).Select(f=>f.GetFileLineNumber())));
#endif
            if (args.Length > 0) { Console.Error.WriteLine(Audit.Code(e)); return 1; }
            MessageBox.Show("FlowDPI could not start. Check local storage.\nНе удалось запустить FlowDPI. Проверьте локальное хранилище."); return 1;
        }
    }
}
#if FLOW_TESTS
partial class Shell
{
    bool smoking;
    public async void Bench(){
        if(smoking)return;smoking=true;
        if(new Engine().Detect()!=Fault.Quarantined)throw new Exception("Invalid build mode");
        using var proc=Process.GetCurrentProcess();
        await Task.Delay(3500);
        var clock=Stopwatch.StartNew();
        var cpu=proc.TotalProcessorTime;
        void Report(string name){
            proc.Refresh();
            double elapsed=clock.Elapsed.TotalMilliseconds;
            double used=(proc.TotalProcessorTime-cpu).TotalMilliseconds;
            Console.WriteLine($"{name} elapsed={elapsed:F1}ms cpu={used:F2}ms normalized={100*used/elapsed/Environment.ProcessorCount:F3}% working={proc.WorkingSet64/1048576d:F1}MiB private={proc.PrivateMemorySize64/1048576d:F1}MiB");
            cpu=proc.TotalProcessorTime;clock.Restart();
        }
        bool soak=Environment.GetEnvironmentVariable("FLOWDPI_QA_SOAK")=="1";
        if(soak){prefs.Smart=false;prefs.UseProxy=true;}
        await Task.Delay(soak?2000:20000);Report("idle");
        Toggle();
        for(int i=0;i<400&&phase is Phase.Initializing or Phase.Analyze;i++)await Task.Delay(100);
        Report("activation "+phase+" "+note);
        if(soak){
            for(int i=1;i<=30;i++){
                await Task.Delay(30000);
                proc.Refresh();
                Report($"sample={i} phase={phase} handles={proc.HandleCount} threads={proc.Threads.Count}");
                if(active==null||phase!=Phase.Online||core.Last?.Good!=true||!proxy.Healthy())throw new Exception("monitor lost");
            }
        }else if(phase==Phase.Direct){
            await Task.Delay(10000);Report("monitoring direct");
        }
        if(active!=null)Toggle();
        for(int i=0;i<100&&active!=null;i++)await Task.Delay(50);
        Report("stop "+phase);
        if(active!=null)throw new Exception();
        page=1;Toggle(true);
        for(int i=0;i<400&&active!=null;i++)await Task.Delay(100);
        Report("diagnostics "+phase);
        Console.WriteLine($"web={core.Last?.Good} tcp_tls={discord} {youtube} quic={quic}");
        if(active!=null)throw new Exception();
        Closed+=(_,_)=>Console.WriteLine($"window closed elapsed={clock.Elapsed.TotalMilliseconds:F1}ms");
        Close();
    }
    public async void Smoke(string dir)
    {
        if (smoking) return;
        smoking = true;
        if(proxy.Detect()==Fault.None){
            core.Id=prefs.Network();
            if(core.Id!=""&&await core.Compare(proxy.Endpoint,default)!=2)throw new Exception("Benchmark UI");
        }
        Status(Phase.Off);
        foreach (var lang in new[] { "en", "ru" })
        {
            prefs.Language = lang; prefs.Theme = lang == "ru" ? 1 : 2; Theme();
            for (page = 0; page < Pages.Length; page++)
            {
                Draw(); UpdateLayout();
                var visual = (FrameworkElement)Content;
                var bmp = new RenderTargetBitmap((int)visual.ActualWidth, (int)visual.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(visual);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
                using var f = File.Create(Path.Combine(dir, lang + page + ".png")); png.Save(f);
            }
        }
        page = 0; Draw();
        var menu = tray.ContextMenuStrip!;
        if (!tray.Visible || menu.Items.Count != 5) throw new Exception();
        Hide(); menu.Items[1].PerformClick();
        if (!IsVisible) throw new Exception();
        // Exercise tray cancellation on the local diagnostic harness, even on a VPN host.
        Choose(false);
        tray.ContextMenuStrip!.Items[2].PerformClick();
        if (active == null) throw new Exception("Tray start failed");
        tray.ContextMenuStrip!.Items[2].PerformClick();
        for (int i = 0; active != null && i < 100; i++) await Task.Delay(100);
        if (active != null || phase != Phase.Off) throw new Exception("Tray stop failed");
        if(proxy.Detect()==Fault.None){
            proxy.Configure(new("127.0.0.1",Tests.FreePort()));
            Choose(true);
        }
        tray.ContextMenuStrip!.Items[2].PerformClick();
        if(active==null)throw new Exception("Restart failed");
        if(prefs.UseProxy){
            for(int i=0;i<100&&phase!=Phase.Online;i++)await Task.Delay(100);
            if(!proxy.Healthy()||phase!=Phase.Online)throw new Exception("Proxy UI");
            Console.WriteLine("PASS verified UI proxy");
            using var child=Process.GetProcessById(proxy.Pid!.Value);
            child.Kill();
            for(int i=0;i<150&&(core.Repairs!=1||phase!=Phase.Online);i++)await Task.Delay(100);
            if(!proxy.Healthy()||phase!=Phase.Online||proxy.Pid==child.Id)throw new Exception("Recovery UI");
            Console.WriteLine("PASS tray session recovered");
            page=7;Draw();
            foreach(var app in browsers.Where(x=>x.Installed)){
                Applications.Set(prefs,app.Id,RoutingMode.Enabled);
                Launch(app,true);
                await runs[app.Id];
                if(app.LastProof!=RouteProof.Proxied)throw new Exception("Test button");
            }
            Console.WriteLine("PASS dashboard routing controls");
            page=0;
            foreach(string language in new[]{"ru","en"}){
                prefs.Language=language;prefs.Theme=language=="ru"?1:2;Theme();Draw();UpdateLayout();
                var root=(FrameworkElement)Content;
                var screen=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
                screen.Render(root);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(screen));
                using var stream=File.Create(Path.Combine(dir,language+"-proxy.png"));encoder.Save(stream);
            }
        }
        Closed+=(_,_)=>{
            if(active!=null || core.Stage!=Stage.Idle || core.Alive)throw new Exception("Session survived shutdown");
            Console.WriteLine("PASS shutdown during active check");
        };
        tray.ContextMenuStrip!.Items[4].PerformClick();
    }
}
#endif
