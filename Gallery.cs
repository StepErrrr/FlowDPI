#if FLOW_TESTS
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Flow;
partial class Shell
{
    bool recording;
    public async void Gallery(string dir){
        if(recording)return;recording=true;
        try{
            prefs.Language="ru";prefs.Theme=2;Theme();Draw();await Task.Delay(1300);
            var app=Process.GetCurrentProcess();var cpu=app.TotalProcessorTime;
            var times=new List<double>();TimeSpan? stamp=null;
            void Frame(object? s,EventArgs e){
                var t=((RenderingEventArgs)e).RenderingTime;
                if(stamp is {} from&&t>from)times.Add((t-from).TotalMilliseconds);
                stamp=t;
            }
            var watch=Stopwatch.StartNew();
            CompositionTarget.Rendering+=Frame;
            await Task.Delay(6000);CompositionTarget.Rendering-=Frame;
            double seconds=watch.Elapsed.TotalSeconds;
            times.Sort();
            Console.WriteLine($"tier={RenderCapability.Tier>>16} motion={Motion} seconds={seconds:F2} renderEvents={times.Count} p95_ms={times.ElementAtOrDefault((int)(times.Count*.95)):F1} cpu%={(app.TotalProcessorTime-cpu).TotalSeconds*100/seconds/Environment.ProcessorCount:F2} cores={Environment.ProcessorCount} MB={app.WorkingSet64/1048576} samples={samples.Count}");
            foreach(string lang in new[]{"ru","en"}){
                prefs.Language=lang;prefs.Theme=lang=="ru"?2:1;Theme();
                page=0;Draw();
                var menu=tray.ContextMenuStrip!;
                menu.Show(new System.Drawing.Point((int)Left+10,(int)Top+60));await Task.Delay(180);
                using(var picture=new System.Drawing.Bitmap(menu.Width,menu.Height)){
                    menu.DrawToBitmap(picture,new System.Drawing.Rectangle(0,0,menu.Width,menu.Height));
                    picture.Save(Path.Combine(dir,lang+"-tray.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                menu.Close();
                for(page=0;page<Pages.Length;page++){
                    Draw();await Task.Delay(page==2?3300:460);UpdateLayout();
                    var v=(FrameworkElement)Content;
                    var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);
                    bmp.Render(v);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using var file=File.Create(Path.Combine(dir,lang+page+".png"));png.Save(file);
                }
            }
            Width=800;Height=575;
            var cost=new List<double>();
            for(page=0;page<Pages.Length;page++){
                watch.Restart();Draw();UpdateLayout();cost.Add(watch.Elapsed.TotalMilliseconds);
                await Task.Delay(60);
            }
            Console.WriteLine($"800x575 layout max_ms={cost.Max():F1} avg_ms={cost.Average():F1}");
            page=0;prefs.Still=true;Draw();
            if(Motion!=0||tray.ContextMenuStrip?.Items.Count!=5)throw new Exception("Motion or tray");
            WindowState=WindowState.Minimized;await Task.Delay(300);
            if(meter.IsEnabled||orb!=null||Content!=null)throw new Exception("Pause");
            Console.WriteLine("PASS 18 views, reduced motion, tray, minimized pause");
        }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
        Close();
    }
}
#endif
