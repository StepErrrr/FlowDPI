using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Net.NetworkInformation;
using System.Diagnostics;
using F=System.Windows.Forms;
using D=System.Drawing;
namespace Flow;

sealed class TraySkin(bool dark):F.ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(F.ToolStripRenderEventArgs e)
        =>e.Graphics.Clear(dark?D.Color.FromArgb(8,18,35):D.Color.AliceBlue);
    protected override void OnRenderMenuItemBackground(F.ToolStripItemRenderEventArgs e){
        if(!e.Item.Selected)return;
        using var fill=new D.SolidBrush(dark?D.Color.FromArgb(20,54,78):D.Color.LightCyan);
        e.Graphics.FillRectangle(fill,2,1,e.Item.Width-4,e.Item.Height-2);
    }
    protected override void OnRenderItemText(F.ToolStripItemTextRenderEventArgs e){
        e.TextColor=dark?(e.Item.Enabled?D.Color.WhiteSmoke:D.Color.Aquamarine):D.Color.MidnightBlue;
        F.TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,e.TextRectangle,e.TextColor,e.TextFormat);
    }
}

partial class Shell
{
    int Motion=>Contrast||prefs.Still||!SystemParameters.ClientAreaAnimation||RenderCapability.Tier==0?0:
        RenderCapability.Tier<0x20000||prefs.Motion==1?1:2;
    Pulse VisualState=>phase switch{
        Phase.Stopping=>Pulse.Return,
        Phase.Error or Phase.Limited=>Pulse.Warning,
        Phase.Off=>Pulse.Rest,
        Phase.Online or Phase.Direct=>Pulse.Live,
        _ when note is "downloadAlt" or "preparingAlt"||trial.State is AltState.Starting or AltState.AwaitingUac=>Pulse.Assemble,
        Phase.Analyze or Phase.Initializing=>Pulse.Gather,
        _=>Pulse.Link
    };
    int lastPage=-1;
    LivingCore? orb;
    Pulse lastPulse;
    int style;
    TextBlock? elapsed,down,up;
    readonly Stopwatch connected=new();
    readonly DispatcherTimer meter=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly Queue<(double rx,double tx)> samples=new();
    (long ticks,Dictionary<string,(long rx,long tx)> counters)? baseline;
    Grid? graph;
    bool sampling;
    int epoch;
    void BeginView(){
        if(VisualState==Pulse.Live&&active!=null)connected.Start();else if(active==null||phase is Phase.Off or Phase.Error or Phase.Stopping or Phase.Limited)connected.Reset();
        meter.Stop();epoch++;
        up=down=elapsed=null;graph=null;
        if(page!=0||!IsVisible||WindowState==WindowState.Minimized)orb=null;
        if(page is not (0 or 2)||!IsVisible||WindowState==WindowState.Minimized){baseline=null;samples.Clear();}
    }
    void StartMeter(){
        if(!IsVisible||WindowState==WindowState.Minimized||page is not (0 or 2))return;
        Plot();meter.Start();TickMeter();
    }
    static Dictionary<string,(long,long)> Counters(){
        var values=new Dictionary<string,(long,long)>();
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType is not
                (NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.FastEthernetT))continue;
            var v=nic.GetIPStatistics();
            values[nic.Id]=(v.BytesReceived,v.BytesSent);
        }
        return values;
    }
    string RateLabel(double value)=>value>=1048576?(value/1048576).ToString("0.00")+L(" MiB/s"," МиБ/с"):
        (value/1024).ToString("0.0")+L(" KiB/s"," КиБ/с");
    async void TickMeter(){
        if(elapsed!=null)elapsed.Text=connected.IsRunning?connected.Elapsed.ToString(@"hh\:mm\:ss"):"– – : – – : – –";
        if(sampling)return;
        sampling=true;
        var id=epoch;
        try{
            var data=await Task.Run(Counters);
            if(id!=epoch||closing)return;
            long time=Stopwatch.GetTimestamp();
            var old=baseline;baseline=(time,data);
            if(old is not {} prev||data.Count==0||data.Count!=prev.counters.Count){ClearGraph();return;}
            double dt=Stopwatch.GetElapsedTime(prev.ticks,time).TotalSeconds;
            if(dt>3){ClearGraph();return;}
            if(dt<.5){baseline=old;return;}
            double rx=0,tx=0;
            foreach(var (key,(r,t)) in data){
                if(!prev.counters.TryGetValue(key,out var v)||r<v.rx||t<v.tx){ClearGraph();return;}
                rx+=r-v.rx;tx+=t-v.tx;
            }
            samples.Enqueue((rx/dt,tx/dt));if(samples.Count>60)samples.Dequeue();
            Plot();
        }catch(NetworkInformationException){if(id==epoch)ClearGraph();}
        catch(UnauthorizedAccessException){if(id==epoch)ClearGraph();}
        finally{sampling=false;}
    }
    void ClearGraph(){samples.Clear();Plot();}
    Brush Violet=>Contrast?Ink:B(dark?"B39AFF":"6241C9");
    void Plot(){
        var (rx,tx)=samples.LastOrDefault();
        if(down!=null)down.Text=samples.Count==0?"—":RateLabel(rx);
        if(up!=null)up.Text=samples.Count==0?"—":RateLabel(tx);
        orb?.Rate(rx+tx);
        if(graph==null)return;
        graph.Children.Clear();
        double w=graph.ActualWidth,h=graph.Height-6;
        if(w<=0)return;
        void Line(Brush ink,PointCollection pts,double width=2)=>graph.Children.Add(new System.Windows.Shapes.Polyline{
            Stroke=ink,StrokeThickness=width,Points=pts,StrokeLineJoin=PenLineJoin.Round});
        for(int i=0;i<5;i++)Line(B("337996B9"),new(){new(0,3+i*h/4),new(w,3+i*h/4)},1);
        if(samples.Count==0)return;
        double peak=Math.Max(1,samples.Max(z=>Math.Max(z.rx,z.tx)));
        foreach(bool incoming in new[]{true,false}){
            var pts=new PointCollection();
            int j=60-samples.Count;
            foreach(var v in samples)pts.Add(new(w*j++/59,3+h*(1-(incoming?v.rx:v.tx)/peak)));
            Line(incoming?Accent:Violet,pts);
        }
    }
    void NetworkPanel(StackPanel p){
        Row(p,L("Traffic · Ethernet & Wi-Fi","Трафик · Ethernet и Wi-Fi"),L("Last 60 samples","Последние 60 замеров"));
        var pair=Pair(p);
        down=Metric(pair.Item1,L("↓  DOWNLOAD","↓  ПРИЁМ"),Accent);
        up=Metric(pair.Item2,L("↑  UPLOAD","↑  ПЕРЕДАЧА"),Violet);
        graph=new Grid{Height=132,Margin=new(0,8,0,10)};
        graph.SizeChanged+=(_,_)=>Plot();p.Children.Add(graph);
        Text(p,L("All apps, including virtual Ethernet. Automatic vertical scale.","Все приложения, включая виртуальный Ethernet. Масштаб по вертикали автоматический."),12,Soft);
        Row(p,L("Last HTTPS response","Последний отклик HTTPS"),Latency);
    }
    string Latency=>core.Last?.Ms is int ms?ms+L(" ms"," мс"):"—";
    TextBlock Metric(StackPanel p,string name,Brush ink){
        Text(p,name,12,ink,true);var value=Text(p,"—",21,Ink,true);value.FontFamily=new("Cascadia Mono, Consolas");return value;
    }
    static (StackPanel,StackPanel) Pair(Panel p){
        var g=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};p.Children.Add(g);
        var a=Stack(g);var b=Stack(g);a.Margin=new(0,0,6,0);b.Margin=new(6,0,0,0);return(a,b);
    }
    void Transition(FrameworkElement item){
        if(Motion==0)return;
        var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        DoubleAnimation Slide(double from,double to)=>new(from,to,TimeSpan.FromMilliseconds(260)){EasingFunction=ease,FillBehavior=FillBehavior.Stop};
        var shift=new TranslateTransform();
        var scale=new ScaleTransform();
        var t=new TransformGroup();t.Children.Add(scale);t.Children.Add(shift);
        item.RenderTransformOrigin=new(.5,0);item.RenderTransform=t;
        shift.BeginAnimation(TranslateTransform.YProperty,Slide(14,0));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,Slide(.976,1));
        item.BeginAnimation(OpacityProperty,Slide(.22,1));
        if(Motion==2&&item is TextBlock){
            var blur=new BlurEffect{Radius=0};item.Effect=blur;
            var a=Slide(4,0);a.Completed+=(_,_)=>item.Effect=null;
            blur.BeginAnimation(BlurEffect.RadiusProperty,a);
        }
    }
    void Banner(StackPanel p){
        if(Contrast)return;
        var (label,info)=page switch{
            1=>(L("Service checks","Проверка сервисов"),L("DNS, TCP, TLS and application responses","DNS, TCP, TLS и ответы приложений")),
            2=>(L("Network activity","Активность сети"),L("Local network","Локальная сеть")+"   "+NetworkName),
            3=>(L("Session log","Журнал сеансов"),L("Measurements and recovery attempts","Замеры и попытки восстановления")),
            4=>(L("Personalization","Персонализация"),L("Interface and startup preferences","Интерфейс и параметры запуска")),
            5=>(L("Portable edition","Портативная версия"),"1.1.0   /   Living Network Preview"),
            6=>("StepErrrr",L("Project and component credits","Проект и его компоненты")),
            7=>(L("Browser sessions","Сеансы браузеров"),L("Application profiles and routing","Профили приложений и маршрутизация")),
            _=>(L("Connection mode","Режим подключения"),prefs.Smart?L("Automatic   /   ALT12","Авто   /   ALT12"):prefs.UseProxy?"ByeDPI   /   SOCKS5":L("Diagnostics","Диагностика"))
        };
        var g=new Grid{Height=96,ClipToBounds=true};
        p.Children.Add(new Border{Child=g,Background=Blend(B(dark?"102038":"D2ECFF"),B(dark?"191738":"E3DFFE"),12),CornerRadius=new(17),Margin=new(0,6,0,9)});
        var shape=new DrawingGroup();
        using(var dc=shape.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new(0,0,340,96));
            for(int i=0;i<32;i++){
                var path=new StreamGeometry();
                using(var stream=path.Open()){
                    stream.BeginFigure(new(0,60),false,false);
                    for(int x=1;x<340;x+=2){
                        double y=47+Math.Sin(x*.023+i*.05+page*.85)*Math.Sin(x*.0092)*(30+i*.69);
                        stream.LineTo(new(x,y),true,true);
                    }
                }
                dc.DrawGeometry(null,new Pen(Blend(B("0005CFEA"),B(i<16?"956A79FF":"9933DEFF"),0),1),path);
            }
        }
        shape.Freeze();
        var art=new Image{Source=new DrawingImage(shape),Width=340,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,12,0)};
        g.Children.Add(art);g.SizeChanged+=(_,_)=>art.Opacity=g.ActualWidth<690?.24:1;
        var content=Stack(g);content.VerticalAlignment=VerticalAlignment.Center;content.Margin=new(20,0,0,0);
        Text(content,label,19,Ink,true);Text(content,info,14,Soft);
    }
    void Scan(StackPanel p){
        bool running=phase is Phase.Analyze or Phase.Test or Phase.Recover;
        var bar=new Grid{Height=3,ClipToBounds=true,Background=B("357597B9"),Margin=new(0,2,0,14)};
        p.Children.Add(bar);
        if(!running)return;
        var line=new Border{Background=Blend(B("0035DDED"),B("55E8FF"),0),Width=105};
        bar.Children.Add(line);
        if(Motion>0){
            var t=new TranslateTransform();line.RenderTransform=t;
            bar.SizeChanged+=(_,_)=>t.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-bar.ActualWidth/2,bar.ActualWidth/2,TimeSpan.FromSeconds(1.6)){RepeatBehavior=RepeatBehavior.Forever,AutoReverse=true});
        }
    }
    void ConsoleView(Panel p,string mode,string engine){
        var frame=Card(p,0);
        var surface=(Border)frame.Parent;
        if(!Contrast){
            surface.Background=dark?Blend(B("ED091828"),B("FA0E1127")):Blend(B("EAF0FFFF"),B("F0EBEFFF"));
            surface.BorderBrush=Blend(B(dark?"6634CFE9":"9875BDDB"),B("51596FD8"));
        }
        var top=new Grid{Margin=new(22,16,22,0)};frame.Children.Add(top);
        var left=Stack(top,true);
        Text(left,"◈   "+mode.ToUpperInvariant(),12,Accent,true);
        Text(left,"    /    "+engine,13,Soft,true);
        elapsed=Text(top,"—",15,Ink,true);elapsed.HorizontalAlignment=HorizontalAlignment.Right;
        elapsed.FontFamily=new("Cascadia Mono, Consolas");elapsed.ToolTip=L("Verified session","Время проверенного соединения");
        int token=Motion+(dark?10:0);
        if(orb==null||lastPulse!=VisualState||style!=token){
            lastPulse=VisualState;style=token;orb=new(lastPulse,dark,Motion);
        }
        if(orb.Parent is Panel old)old.Children.Remove(orb);
        frame.Children.Add(orb);
        if(Contrast)orb.Visibility=Visibility.Collapsed;
        Text(frame,State,29,VisualState==Pulse.Warning&&!Contrast?B(dark?"FFAB86":"B63819"):Ink,true,true);
        Text(frame,Note,14,Soft,false,true).Margin=new(22,1,22,13);
        var power=Button(frame,"⏻    "+ActionName,()=>Toggle(),true);
        power.HorizontalAlignment=HorizontalAlignment.Center;power.MinWidth=236;power.Height=49;
        power.Margin=new(0,4,0,22);power.FontSize=17;
        if(!Contrast){
            power.Foreground=B("021927");
            power.Background=Blend(B("62FAED"),B("62BBFF"),15);
            if(Motion==2)power.Effect=new DropShadowEffect{BlurRadius=24,ShadowDepth=0,Opacity=.38,Color=B("15CAFF").Color};
        }
        var pair=Pair(p);
        bool web=core.VerifiedBrowser!=null&&core.Alive;
        void Service(StackPanel slot,string name,string detail,bool? ok,Brush hue){
            var panel=Card(slot,15);
            Row(panel,name,Answer(ok),ok==true?Accent:ok==false&&!Contrast?B(dark?"FFA699":"AB3511"):Soft);
            Text(panel,detail,12,Soft);
            ((Border)panel.Parent).BorderBrush=hue;
        }
        Service(pair.Item1,"Discord",web?"API  +  WebSocket":"Web  +  WebSocket",web?true:core.Last?.Discord,B("677F78EF"));
        Service(pair.Item2,"YouTube",web?L("Metadata + thumbnail","Метаданные и миниатюра"):L("Website + metadata","Сайт и метаданные"),web?true:core.Last?.Youtube,B("65E16B90"));
        Row(p,L("HTTPS response","Отклик HTTPS"),Latency);
    }
}
