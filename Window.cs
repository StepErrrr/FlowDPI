using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using F = System.Windows.Forms;
using System.Globalization;
namespace Flow;

partial class Shell : Window
{
    readonly Memory prefs;
    readonly Store db;
    readonly Core core;
    readonly ByeDpi proxy;
    bool engineLost;
    bool measuredViaProxy;
    readonly F.NotifyIcon tray = new();
    readonly BitmapSource brandIcon;
    bool initialized;
    readonly SemaphoreSlim change = new(0, 1);
    CancellationTokenSource? active;
    Phase phase;
    string note = "";
    int page;
    bool dark, closing, trialRunning;
    readonly Flowseal trial=new();
    Transport? discord, youtube;
    bool? udp,quic;
    int? cdn;
    bool? media;

    string Explain(Fault f) => f switch
    {
        Fault.Port=>L("Local port in use. Change it in Settings.","Порт занят. Измените его в настройках."),
        Fault.Handshake=>L("SOCKS5 handshake failed","Сбой согласования SOCKS5"),
        Fault.Quarantined => L("Engine blocked. See About.", "Движок заблокирован. См. «О программе»."),
        Fault.Download => L("ALT12 download failed. Check access to GitHub and reconnect.","Не удалось скачать ALT12. Проверьте доступ к GitHub и повторите подключение."),
        Fault.Missing => L("External engine files missing", "Отсутствуют файлы внешнего движка"),
        Fault.DriverMissing => L("WinDivert files missing", "Отсутствуют файлы WinDivert"),
        Fault.Integrity => L("Unexpected files or hash mismatch", "Неизвестные файлы или несовпадение хеша"),
        Fault.Permissions => L("Unsafe permissions or insufficient access", "Небезопасные права или доступ запрещён"),
        Fault.Version => L("Engine version unconfirmed", "Версия движка не подтверждена"),
        Fault.Arguments => L("Incompatible strategy", "Несовместимая стратегия"),
        Fault.Conflict => L("Session or network state changed", "Изменилось состояние сеанса или сети"),
        Fault.Tunnel => L("VPN or tunnel detected. ALT12 needs a direct connection.","Обнаружен VPN или туннель. Для ALT12 нужна прямая сеть."),
        Fault.NetworkChanged => L("Network changed. Check again.","Сеть изменилась. Повторите проверку."),
        Fault.Route => L("Check proxy, default route and active adapters.","Проверьте прокси, маршрут и активные адаптеры."),
        Fault.Protection => L("Defender protection not verified","Не удалось подтвердить защиту Defender"),
        Fault.FilterProcess => L("Another winws or ciadpi process detected","Обнаружен отдельный процесс winws или ciadpi"),
        Fault.OtherDriver => L("WinDivert is in use or changing state. Owner not verified.","WinDivert занят или меняет состояние. Владелец не подтверждён."),
        Fault.StaleDriver => L("WinDivert is stopped but still registered","WinDivert остановлен, но служба осталась"),
        Fault.OldStage => L("Check the temporary FlowDPI folder","Проверьте временную папку FlowDPI"),
        Fault.Busy => L("Another session is already starting or active","Другой сеанс запускается или уже активен"),
        Fault.ApprovalCancelled => L("UAC cancelled. ALT12 did not start.","Запрос UAC отменён. ALT12 не запущен."),
        Fault.ElevatedUI => L("Open FlowDPI as a standard user","Откройте FlowDPI без прав администратора"),
        Fault.Driver => L("WinDivert initialization unconfirmed", "Запуск WinDivert не подтверждён"),
        Fault.Timeout => L("Startup timed out", "Истекло время запуска"),
        Fault.Exited => L("Engine exited unexpectedly", "Движок неожиданно завершился"),
        Fault.Cleanup => L("Shutdown unconfirmed. Check running processes.", "Остановка не подтверждена. Проверьте процессы."),
        Fault.Unsupported => L("Requires Windows x64 1809+", "Требуется Windows x64 1809+"),
        _ => L("Worker initialization failed", "Не удалось запустить вспомогательный процесс")
    };
    bool Ru => prefs.Language == "ru" || prefs.Language == "auto" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
    string L(string en, string ru) => Ru ? ru : en;
    string AltStatus => phase==Phase.Stopping&&trialRunning?L("Stopping","Остановка"):trial.State switch{
        AltState.AwaitingUac=>L("Awaiting UAC","Ожидание UAC"),
        AltState.Starting=>L("Starting","Запуск"),
        AltState.Running when trial.Healthy()=>L("Running","Работает"),
        AltState.Running or AltState.Stopping=>L("Stopping","Остановка"),
        AltState.Error=>L("Error","Ошибка"),
        _=>L("Stopped","Остановлен")
    };
    string[] Pages => ["FlowDPI", L("Diagnostics", "Диагностика"), L("Networks", "Сети"), L("History", "История"), L("Settings", "Настройки"), L("Updates", "Обновления"), L("About", "О программе"),L("Applications","Приложения")];
    string State => trialRunning&&trial.State is AltState.AwaitingUac or AltState.Stopping ? AltStatus :
        new[] { L("Disconnected", "Отключено"), L("Diagnosing", "Диагностика"), L("Checking access", "Проверка доступа"), L("Access verified", "Доступ проверен"), L("Recovering", "Восстановление"), L("Limited connectivity", "Доступ ограничен"), L("Error", "Ошибка"), L("Initializing", "Инициализация"), L("Stopping", "Остановка"), L("Direct access", "Прямой доступ") }[(int)phase];
    string ActionName => active!=null?L("Disconnect","Отключить"):prefs.Smart?L("Connect","Подключить"):prefs.LaunchTarget is {} target?
        L("Start · ","Запустить · ")+target:L("Start", "Включить");
    readonly Dictionary<string,SolidColorBrush> palette=new();
    SolidColorBrush B(string hex){
        if(palette.TryGetValue(hex,out var brush))return brush;
        brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
        brush.Freeze();return palette[hex]=brush;
    }
    bool mica;
    static bool Contrast=>SystemParameters.HighContrast;
    ControlTemplate? buttonTemplate,powerTemplate;
    static LinearGradientBrush Blend(SolidColorBrush a,SolidColorBrush b,double angle=65){
        var brush=new LinearGradientBrush(a.Color,b.Color,angle);brush.Freeze();return brush;
    }
    Brush Ink => Contrast?SystemColors.WindowTextBrush:dark ? B("F2F6FF") : B("122747");
    Brush Soft => Contrast?SystemColors.WindowTextBrush:dark ? B("B8C6DA") : B("455C78");
    Brush Accent => Contrast?SystemColors.HotTrackBrush:dark ? B("94C5FF") : B("1857BA");
    Brush Glass => Contrast?SystemColors.WindowBrush:!mica?(dark?B("202937"):B("FFFFFF")):
        dark?B("B4212D41"):B("CAFFFFFF");
    static Thickness Gap(double n) => new(n);
    static StackPanel Stack(Panel parent, bool row = false)
    {
        var s = new StackPanel { Orientation = row ? Orientation.Horizontal : Orientation.Vertical };
        parent.Children.Add(s); return s;
    }
    TextBlock Text(Panel p, string s, double size = 14, Brush? color = null, bool bold = false, bool center = false)
    {
        var t = new TextBlock
        {
            Text = s,
            FontSize = size,
            Foreground = color ?? Ink,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
            Margin = new(0, 3, 0, 3),
            TextAlignment = center ? TextAlignment.Center : TextAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        p.Children.Add(t); return t;
    }
    StackPanel Card(Panel p, int pad = 17)
    {
        var s = new StackPanel();
        p.Children.Add(new Border
        {
            Background = Glass,
            CornerRadius = new(21),
            Padding = Gap(pad),
            Margin = new(0, 6, 0, 6),
            Child = s,
            BorderBrush = Contrast?SystemColors.WindowTextBrush:dark?B("354E678B"):B("BAC9DAED"),
            BorderThickness = Gap(1)
        });
        return s;
    }
    Button Button(Panel p, string title, Action click, bool selected = false)
    {
        var b = new Button
        {
            Content = title,
            Foreground = selected ? Contrast?SystemColors.HighlightTextBrush:Brushes.White : Ink,
            Background = selected ? Contrast?SystemColors.HighlightBrush:Blend(B("2666D6"),B("1552BA")) : Glass,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Padding = new(15, 10, 15, 10),
            Margin = new(0, 4, 7, 4),
            Cursor = System.Windows.Input.Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            BorderThickness = Gap(0)
        };
        b.Template = buttonTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
              <Border Name="Surface" CornerRadius="12" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
                <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Surface" Property="Opacity" Value=".58"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Surface" Property="BorderBrush" Value="{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}"/><Setter TargetName="Surface" Property="BorderThickness" Value="2"/></Trigger>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Surface" Property="Opacity" Value=".78"/></Trigger>
                <Trigger Property="IsPressed" Value="True"><Setter TargetName="Surface" Property="Opacity" Value=".6"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
            """);
        b.Click += (_, _) => click(); p.Children.Add(b); return b;
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint hwnd, int key, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(nint hwnd, int[] margins);
    void Theme()
    {
        dark = prefs.Theme == 2 || prefs.Theme == 0 && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        var h = new WindowInteropHelper(this).Handle;
        int d = dark ? 1 : 0, back = 2;
        DwmSetWindowAttribute(h, 20, ref d, 4);
        mica=!prefs.Opaque&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22621)&&!Contrast&&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1) is not 0&&
            DwmSetWindowAttribute(h,38,ref back,4)==0&&DwmExtendFrameIntoClientArea(h,[-1,-1,-1,-1])==0;
        if(!mica&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22621)){
            back=1;DwmSetWindowAttribute(h,38,ref back,4);DwmExtendFrameIntoClientArea(h,[0,0,0,0]);
        }
        var bg=Contrast?SystemColors.WindowBrush:dark?B("101727"):B("EDF3FC");
        HwndSource.FromHwnd(h)!.CompositionTarget.BackgroundColor=mica?Colors.Transparent:bg.Color;
        Background=mica?Brushes.Transparent:bg;
    }
    void AppearanceChanged(object sender,UserPreferenceChangedEventArgs args){
        if(!closing)Dispatcher.InvokeAsync(()=>{if(initialized&&!closing){Theme();Draw();}});
    }
    public Shell(Store store, Memory memory, IEnumerable<IEngine> adapters,Task<string> initialNetwork)
    {
        prefs = memory; db = store;
        proxy=adapters.OfType<ByeDpi>().Single();
        proxy.Configure(new(prefs.ProxyHost,prefs.ProxyPort));
        if(prefs.Smart||prefs.UseProxy&&proxy.Detect()!=Fault.None)prefs.UseProxy=false;
#if NATIVE_KIT && YT_ALT12 && !FLOW_TESTS
        trial.Discover(KitConsole.Archive);
#endif
        core = new(memory, Flowseal.Installed?adapters.Append(trial):adapters, Probes.Run, Save, Status);
        trial.Changed=()=>{if(!closing)Draw();};
        foreach(var app in browsers)app.Changed+=()=>{if(!closing)Draw();};
        proxy.Lost+=()=>Dispatcher.InvokeAsync(()=>{
            if(active==null||active.IsCancellationRequested||!prefs.UseProxy||proxy.Healthy()||trialRunning||prefs.Smart&&core.Current.Adapter!=ByeDpi.Id)return;
            engineLost=true;
            foreach(var app in browsers)app.Dispose();
            Status(Phase.Recover,"repair");
            WakeMonitor();
        });
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        Width = 904; Height = 816; MinWidth = 740; MinHeight = 590; Title = "FlowDPI";
        FontFamily = new("Segoe UI Variable, Segoe UI"); WindowStartupLocation = WindowStartupLocation.CenterScreen;
        tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        brandIcon=Imaging.CreateBitmapSourceFromHIcon(tray.Icon!.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(40,40));
        brandIcon.Freeze();
        tray.DoubleClick += (_, _) => Open();
        SourceInitialized += (_, _) => {
            initialized=true;
            if(initialNetwork.IsCompletedSuccessfully)core.Id=initialNetwork.Result;
            Theme();Draw();
        };
        ContentRendered += async (_,_)=>{
            if(closing)return;
            Menu();tray.Visible=true;
            RefreshTunnel();
            if(core.Id!=""||active!=null)return;
            var id=await initialNetwork;
            if(!closing&&active==null&&core.Id==""&&networkEvent==0&&id!=""){core.Id=id;Draw();}
        };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && prefs.Tray) Hide(); Draw(); };
        IsVisibleChanged += (_, _) => { if (IsInitialized && IsLoaded) Draw(); };
        NetworkChange.NetworkAddressChanged += Changed;
        NetworkChange.NetworkAvailabilityChanged += AvailabilityChanged;
        SystemEvents.PowerModeChanged+=PowerChanged;
        SystemEvents.UserPreferenceChanged+=AppearanceChanged;
        Closing += async (_, e) =>
        {
            if (closing) return;
            e.Cancel = true; IsEnabled = false; if (active != null) { Status(Phase.Stopping); active.Cancel(); }
            while (active != null) await Task.Delay(60);
            await Task.Yield();
            if (closing) return;
            closing = true; NetworkChange.NetworkAddressChanged -= Changed; NetworkChange.NetworkAvailabilityChanged -= AvailabilityChanged; SystemEvents.PowerModeChanged-=PowerChanged;
            SystemEvents.UserPreferenceChanged-=AppearanceChanged;
            var icon=tray.Icon;
            tray.ContextMenuStrip?.Dispose();tray.Dispose();icon?.Dispose();Close();
        };
    }
    void PowerChanged(object sender,PowerModeChangedEventArgs e){
        if(e.Mode is PowerModes.Suspend or PowerModes.Resume)Changed(sender,e);
    }
    void AvailabilityChanged(object? sender,NetworkAvailabilityEventArgs e)=>Changed(sender,e);
    int networkEvent;
    void WakeMonitor(){if(change.CurrentCount==0)try{change.Release();}catch(SemaphoreFullException){}}
    void Changed(object? sender, EventArgs e){
        core.NetworkTransition(e is PowerModeChangedEventArgs);
        WakeMonitor();
        int generation=Interlocked.Increment(ref networkEvent);
        Dispatcher.InvokeAsync(async ()=>{
            if(closing)return;
            if(!await core.WaitForNetwork(default))return;
            if(generation!=Volatile.Read(ref networkEvent)||closing)return;
            RefreshTunnel();
            if(active==null)RefreshNetwork();
        });
    }
    TunnelState displayedTunnel=TunnelState.Unknown;
    async void RefreshTunnel(){
        int epoch=Volatile.Read(ref networkEvent);
        var link=await Task.Run(LinkCheck.State);
        if(closing||epoch!=Volatile.Read(ref networkEvent)||link==displayedTunnel)return;
        displayedTunnel=link;
        Draw();
    }
    async void RefreshNetwork(){
        int epoch=Volatile.Read(ref networkEvent);
        string id;
        try{id=await Task.Run(prefs.Network).WaitAsync(TimeSpan.FromSeconds(5));}
        catch(NetworkInformationException){id="";}
        catch(TimeoutException){return;}
        if(closing||active!=null||epoch!=Volatile.Read(ref networkEvent)||id==core.Id)return;
        core.Id=id;core.Last=null;core.ResetBudget();
        discord=youtube=null;udp=quic=null;cdn=null;media=null;
        Status(Phase.Off,"networkChanged");
    }
    void Open() { Show(); WindowState = WindowState.Normal; Activate(); Draw(); }
    void Save()
    {
        try { db.Save(prefs); }
        catch when (active == null) { MessageBox.Show(L("Unable to save settings.", "Не удалось сохранить настройки.")); }
    }
    void Status(Phase ph, string reason = "")
    {
        if (active?.IsCancellationRequested == true && ph is not (Phase.Error or Phase.Off or Phase.Stopping)) return;
        if (ph == Phase.Online && core.Verified != Phase.Online) { ph = Phase.Limited; reason = "Exited"; }
        phase = ph; note = reason; Draw();
    }
    async void Toggle(bool once = false,bool compare=false,BrowserRoute? browser=null)
    {
        if (active != null) { if (!active.IsCancellationRequested) { Status(Phase.Stopping); active.Cancel(); } return; }
        if (!IsEnabled) return;
        if(trial.Blocked){Status(Phase.Error,"Cleanup");return;}
        if(!once&&!compare&&browser==null&&prefs.LaunchTarget is {} target)browser=browsers[(int)target];
        using var c = active = new CancellationTokenSource();
        var t = c.Token;
        bool startAlt=false,initialClick=true;
        browserTest=browser?.Id;
        engineLost=false;core.ResetBudget();
        measuredViaProxy=prefs.UseProxy&&!once;
        try
        {
            Status(Phase.Initializing);
            core.Id = await Task.Run(prefs.Network,t).WaitAsync(TimeSpan.FromSeconds(5),t);
            core.Last = null; discord = youtube = null; udp=quic=null;cdn=null;media=null;
            Status(Phase.Analyze);
            if(browser!=null){await BrowserSession(browser,t);return;}
            if(compare){
                compared=await core.Compare(proxy.Endpoint,t);
                Status(Phase.Off,"compared");return;
            }
            if (once)
            {
                core.Last = await Probes.Run(t);
                if(core.Id!=""){
                    var direct=new Validation(core.Id);
                    await direct.Round(0,"baseline",null,t);
                    direct.Commit(prefs,Origin.Diagnostic);
                    Save();
                }
#if FLOW_TESTS
                var checks=await Task.WhenAll(Lab.Tls(t),Lab.Tls(t));
#else
                var checks = await Task.WhenAll(Transport.Test("discord.com", 443, t), Transport.Test("www.youtube.com", 443, t));
#endif
                discord = checks[0]; youtube = checks[1];
                var localUdp = Transport.UdpLoopback(t);
                var http3 = Transport.Quic(t);
                var cdnCheck = Probes.Cdn(null,t);
                var mediaCheck = Probes.Media(null,t);
                await Task.WhenAll(localUdp,http3,cdnCheck,mediaCheck);
                udp=await localUdp; quic=await http3;
                cdn=await cdnCheck; media=await mediaCheck;
                t.ThrowIfCancellationRequested();
                Status(core.Last.Good ? Phase.Off : Phase.Limited, core.Last.Good ? "done" : Reason()); return;
            }
            int failures = 0;
            change.Wait(0);
            bool first = true;
            while (true)
            {
                t.ThrowIfCancellationRequested();
                var id = first ? core.Id : await Task.Run(prefs.Network,t).WaitAsync(TimeSpan.FromSeconds(5),t);
                if (id != core.Id) { Status(Phase.Stopping); await CloseApps();await core.Stop();engineLost=false; core.Id = id; first = true; failures = 0; core.Last = null; discord = youtube = null; udp=quic=null;cdn=null;media=null; }
                bool ok;
                if(prefs.Smart){
                    if(first){core.ResetBudget();BindSmartNetwork();}
                    if(initialClick&&!prefs.PreferDirect){startAlt=true;break;}
                    var result=await SmartRoute(t);
                    measuredViaProxy=false;
                    if(result==null&&core.Stage==Stage.Idle){
                        startAlt=initialClick;
                        if(!startAlt)Status(Phase.Limited,"reconnectAlt");
                        break;
                    }
                    initialClick=false;
                    ok=result==true;
                }
                else if(prefs.UseProxy)ok=await CheckRoute(t);
                else if (first) ok = await core.Cycle(false, t);
                else
                {
                    ok = await core.Monitor(t);
                    if (!ok) ok = await core.Cycle(true, t);
                }
                if(first&&prefs.UseProxy&&ok&&proxy.Healthy()){
                    var via=new SocksRoute(proxy.Endpoint);
                    cdn=await Probes.Cdn(via,t);
                    if(proxy.Healthy())media=await Probes.Media(via,t);
                }
                first = false;
                t.ThrowIfCancellationRequested();
                ok = ok && (core.Verified is Phase.Direct or Phase.Online);
                if (ok) { Status(core.Verified); failures = 0; }
                else
                {
                    Status(Phase.Limited, Reason());
                    failures=Math.Min(failures+1,3);
                    if (failures>=3&&!(prefs.Smart&&core.Alive)||prefs.UseProxy&&core.Stage==Stage.Idle) break;
                }
                if (await change.WaitAsync(TimeSpan.FromSeconds(ok ? (prefs.Smart?core.SmartDelay():90) : 60 * failures), t))
                {
                    if(!engineLost&&!await core.WaitForNetwork(t)){Status(Phase.Limited,"networkChanged");break;}
                }
            }
        }
        catch (OperationCanceledException) { if(engineLost)Status(Phase.Error,"Exited");else Status(Phase.Stopping); }
        catch (EngineException err) { Status(Phase.Error, err.Kind.ToString()); }
        catch (TimeoutException) { Status(Phase.Error, "Timeout"); }
        catch (FileNotFoundException) { Status(Phase.Limited, "missing"); }
        catch (InvalidOperationException ex) when (ex.Message == "conflict") { Status(Phase.Limited, "conflict"); }
        catch (System.ComponentModel.Win32Exception) { Status(Phase.Error, "admin"); }
        catch (Exception ex) { if (Debugger.IsAttached) Debug.WriteLine(ex.GetType().Name); Status(Phase.Error, "issue"); }
        finally
        {
            try { try{await CloseApps();}finally{await core.Stop();} if (phase == Phase.Stopping) Status(Phase.Off); } catch { Status(Phase.Error, "stop"); }
            core.GuardNetwork(null);
            browserTest=null;
            active = null;
            if (note == "running") note = "possible";
            if(startAlt&&!t.IsCancellationRequested&&!closing&&phase!=Phase.Error&&core.Stage==Stage.Idle)
                RunTrial(true);
            else if(prefs.Smart&&core.Stage==Stage.Idle&&!closing)RefreshNetwork();
            Draw();
        }
    }
    string Reason() => core.Last switch
    {
        { Internet: false } => "offline", { Outage: true } => "outage", { DnsFailed: true } => "dns",
        _ when core.Alive => "running",
        _ => "possible"
    };
    string Note => note switch
    {
        "networkChanged"=>L("Network changed · check again","Сеть изменилась · повторите проверку"),
        "altRetry"=>L("Rechecking ALT12 before rollback","Повторная проверка ALT12 перед откатом"),
        "altRollback"=>L("ALT12 stopped · direct recheck failed","ALT12 остановлен · прямая проверка не пройдена"),
        "preparingAlt"=>L("Preparing ALT12 · verifying package","Подготовка ALT12 · проверка пакета"),
        "downloadAlt"=>L("Preparing ALT12 · downloading from GitHub","Подготовка ALT12 · загрузка с GitHub"),
        "reconnectAlt"=>L("Reconnect to start ALT12","Для запуска ALT12 повторите подключение"),
        "altMeasured"=>L("ALT12 · web checks passed · playback and voice unverified","ALT12 · веб-проверки пройдены · видео и голос не проверены"),
        "partial"=>L("ALT12 active · one service unavailable","ALT12 работает · один сервис недоступен"),
        "trial"=>L("Flowseal · compatibility unverified","Flowseal · совместимость не проверена"),
        "trialDone"=>L("Trial stopped · compatibility unverified","Тест остановлен · совместимость не проверена"),
        "repair"=>L("Rechecking the proxy","Повторная проверка прокси"),
        "compared"=>L("Profiles reachable · ","Доступ через профили · ")+compared+"/2 · "+Pages[2],
        "proxy"=>L("Proxy ready · SOCKS5 ","Прокси готов · SOCKS5 ")+proxy.Endpoint,
        "done" => L("Direct diagnostics complete", "Прямая диагностика завершена"),
        "missing" => L("Engine missing or unverified. See About.", "Движок отсутствует или не прошёл проверку. См. «О программе»."),
        "conflict" => L("Another traffic filter is active. Check running apps.", "Активен другой фильтр трафика. Проверьте запущенные приложения."),
        "offline" => L("No successful web checks. Check connectivity.", "Нет успешных веб-проверок. Проверьте подключение."),
        "dns" => L("DNS resolution failed.", "Ошибка разрешения DNS."),
        "outage" => L("Discord reports a major incident.", "Discord сообщает о крупном сбое."),
        "possible" => L("Service checks incomplete.","Доступность сервисов не подтверждена."),
        "running" => L("Engine running. Service unavailable.", "Движок работает. Сервис недоступен."),
        "failed" => L("Access could not be restored.", "Восстановить доступ не удалось."),
        "admin" => L("Windows could not start the operation.", "Windows не удалось выполнить операцию."),
        "issue" => L("Check storage and engine permissions.", "Проверьте доступ к хранилищу и движку."),
        "stop" => L("Could not confirm shutdown.", "Не удалось подтвердить остановку."),
        "" when phase == Phase.Direct => L("Monitoring · Engine off", "Мониторинг · Движок выключен"),
        "" when phase == Phase.Online => L("FlowDPI via SOCKS5 · ","FlowDPI через SOCKS5 · ")+proxy.Endpoint,
        _ when Enum.TryParse<Fault>(note, out var fault) => Explain(fault),
        "" when phase == Phase.Off => prefs.Smart?AltHint:ActionName,
        _ => note
    };
    void Menu()
    {
        tray.Text = "FlowDPI · " + State;
        if (tray.ContextMenuStrip is { } current)
        {
            string[] labels = [State, L("Open", "Открыть"), ActionName, Pages[1], L("Exit", "Выход")];
            for (int i = 0; i < labels.Length; i++) current.Items[i].Text = labels[i];
            return;
        }
        var menu = new F.ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false};
        menu.Items.Add(State).Enabled = false;
        menu.Items.Add(L("Open", "Открыть"), null, (_, _) => Open());
        menu.Items.Add(ActionName, null, (_, _) => Toggle());
        menu.Items.Add(Pages[1], null, (_, _) => { page = 1; Open(); if (active == null) Toggle(true); });
        menu.Items.Add(L("Exit", "Выход"), null, (_, _) => Close());
        tray.ContextMenuStrip = menu;
    }
    UIElement? animated;
    void Draw()
    {
        if(!initialized||closing)return;
        animated?.BeginAnimation(OpacityProperty, null); animated = null;
        if(tray.Visible)Menu();
        if (!IsVisible && IsLoaded || WindowState == WindowState.Minimized) { Content = null; return; }
        var root = new Grid { Background = Contrast?SystemColors.WindowBrush:!mica?Background:
            dark?Blend(B("97192743"),B("A6131A2C")):Blend(B("BDE7F2FF"),B("A6F4F2FF")) };
        Content = root;
        root.ColumnDefinitions.Add(new() { Width = new(196) });
        root.ColumnDefinitions.Add(new());
        var nav = Stack(root); nav.Margin = new(17, 24, 0, 0);
        var brand = Stack(nav, true); brand.Margin = new(7, 0, 0, 35);
        brand.Children.Add(new Image { Source = brandIcon, Width = 34, Margin = new(0, 0, 10, 0) });
        Text(brand, "FlowDPI", 22, Ink, true);
        if(ActualHeight>684){
            var build=Text(root,"1.0.0  ·  Portable",11,Soft,true);
            build.VerticalAlignment=VerticalAlignment.Bottom;build.Margin=new(29,0,0,24);
        }
        string[] icons = ["\uE80F", "\uE9D9", "\uE968", "\uE81C", "\uE713", "\uE895", "\uE946","\uE71D"];
        foreach(int i in new[]{0,7,1,2,3,4,5,6})
        {
            int ix = i;
            var label = i == 0 ? L("Home", "Главная") : Pages[i];
            var b = Button(nav, label, () => { page = ix; Draw(); }, i == page);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            if(i!=page&&!Contrast)b.Background=Brushes.Transparent;
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Text(line, icons[i], 16, b.Foreground); icon.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"); icon.Width = 28;
            Text(line, label, 14, b.Foreground, true); b.Content = line;
            AutomationProperties.SetName(b, label);
            if (i == 4) b.Margin = new(0, 22, 7, 4);
        }
        var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new(20, 22, 28, 20) };
        root.Children.Add(sc); Grid.SetColumn(sc, 1);
        var main = new StackPanel(); sc.Content = main;
        if (page == 0) Home(main);
        else { Text(main, Pages[page], 27, Ink, true).Margin = new(0, 0, 0, 14); Advanced(main); }
    }
    string Answer(bool? b) => b == null ? "—" : b.Value ? L("Available", "Доступно") : L("Failed", "Сбой");
    string NetworkName => core.Id == "" ? "—" : "#" + core.Id[..6];
    void Row(Panel p, string key, string value, Brush? color = null)
    {
        var g = new Grid { Margin = new(0, 4, 0, 4) }; p.Children.Add(g);
        g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Text(g, key, 15, Ink, true); Grid.SetColumn(Text(g, value, 14, color ?? Soft), 1);
    }
    void Choose(bool use,bool smart=false){
        if(active!=null)return;
        prefs.UseProxy=use&&!smart;prefs.Smart=smart;core.ResetBudget();
        core.Last=null;discord=youtube=null;udp=quic=null;cdn=null;media=null;measuredViaProxy=false;
        Save();Status(Phase.Off);
    }
    string AltHint=>prefs.PreferDirect?L("Direct first, then ALT12 with UAC","Сначала напрямую, затем ALT12 с UAC"):
        L("ALT12 · automatic setup · Windows approval required","ALT12 · автоматическая подготовка · потребуется UAC");
    void Home(Panel p)
    {
        var a = core.Last;
        var mode=Stack(p,true);
        var direct=Button(mode,L("Diagnostics","Диагностика"),()=>Choose(false),!prefs.UseProxy&&!prefs.Smart);
        var smart=Button(mode,L("Smart","Авто"),()=>Choose(false,true),prefs.Smart);
        smart.IsEnabled=direct.IsEnabled=active==null;
        smart.ToolTip=AltHint;
        Button(mode,"⚙",()=>{page=4;Draw();}).ToolTip=Pages[4];
        var modeName=trialRunning&&(!prefs.Smart||kitSession)?L("Flowseal trial","Тест Flowseal"):prefs.Smart?L("Smart","Авто"):prefs.UseProxy?L("Manual SOCKS5","Ручной SOCKS5"):L("Diagnostics","Диагностика");
        var engine=proxy.Healthy()?"ByeDPI":trialRunning||prefs.Smart||trial.Blocked?"ALT12 · "+AltStatus:L("Off","Выключен");
        Row(p,modeName+" · "+L("Engine","Движок")+" · "+engine,L("Network  ", "Сеть  ") + NetworkName,Accent);

        var hero = Card(p, 17);
        if(!Contrast&&mica)((Border)hero.Parent).Background=dark?Blend(B("D5293D5A"),B("C41C2539")):Blend(B("F7FFFFFF"),B("C7E0EFFF"));
        var stage = new Grid { Height = prefs.UseProxy?130:156 }; hero.Children.Add(stage);
        var hue = phase switch{
            Phase.Direct or Phase.Online=>"008473", Phase.Recover or Phase.Limited=>"A45A14",
            Phase.Error=>"BA374C",_=>"2968DB"
        };
        foreach (int n in prefs.UseProxy?new[]{130,114,100}:new[] { 156, 136, 116 })
        {
            stage.Children.Add(new Border { Width = n, Height = n, CornerRadius = new(n / 2), Background = Contrast?Brushes.Transparent:B("0F" + hue), BorderBrush = Contrast?SystemColors.WindowTextBrush:B("36" + hue), BorderThickness = Gap(1) });
        }
        var power = Button(stage, "\uE7E8", () => Toggle());
        power.Width=power.Height=prefs.UseProxy?88:100; power.Margin=Gap(0);
        power.FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");power.FontSize=40;
        power.Foreground=Contrast?SystemColors.HighlightTextBrush:Brushes.White;
        power.Background=Contrast?SystemColors.HighlightBrush:Blend(B(hue),B(hue switch{
            "008473"=>"005D56","A45A14"=>"79400F","BA374C"=>"85253B",_=>"1745B0"}),78);
        power.Template = powerTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
          <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
            <Border Name="ring" CornerRadius="65" BorderThickness="2" BorderBrush="#9FFFFFFF" Background="{TemplateBinding Background}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="ring" Property="Opacity" Value=".86"/></Trigger>
              <Trigger Property="IsPressed" Value="True"><Setter TargetName="ring" Property="Opacity" Value=".65"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
          """);
        power.ToolTip = ActionName; AutomationProperties.SetName(power, ActionName);
        if (!Contrast&&!prefs.Still&&SystemParameters.ClientAreaAnimation&&IsVisible&&phase is Phase.Analyze or Phase.Recover or Phase.Test or Phase.Initializing)
        {
            var pulse=new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(850)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop};
            animated = stage.Children[0]; animated.BeginAnimation(OpacityProperty, pulse);
        }
        Text(hero, State, 25, Ink, true, true); Text(hero, Note, 14, Soft, false, true);
        var action = Text(hero, ActionName, 15, Accent, true, true); action.Margin = new(0, 10, 0, 0);
        action.Cursor = System.Windows.Input.Cursors.Hand; action.MouseLeftButtonUp += (_, _) => Toggle();
        var info = Card(p,14);
        if(prefs.UseProxy||prefs.Smart||trialRunning){
            var profile=core.Current==Plan.Direct?(active==null?"—":L("Direct","Напрямую")):core.Current.Profile;
            Row(info,L("Profile","Профиль")+" · "+profile,
                (core.RolledBack?L("Rollback · ","Откат · "):"")+L("Recovery attempts · ","Попыток восстановления · ")+core.Repairs+" / 1");
        }
        if(prefs.Smart){
            var last=core.Remembered();
            Row(info,L("Last verified","Последняя успешная"),last==null?"—":last==Plan.Direct?L("Direct","Напрямую"):last.Profile);
            var trend=core.HistoryFor(core.Id,active==null?last??Plan.Direct:core.Current);
            string state=core.Id==""?L("Paused","Пауза"):trend.Count==0?L("Awaiting checks","Ожидание проверок"):
                L("Successful ","Успешно ")+(trend.Count-trend.Failures)+"/"+trend.Count;
            Row(info,L("Local learning","Локальное обучение"),state);
        }
        if(core.VerifiedBrowser is {} verified&&core.Alive){
            Row(info,verified+" · Discord API + WebSocket",Answer(true),Accent);
            Row(info,L("YouTube · metadata + thumbnail","YouTube · метаданные и миниатюра"),Answer(true),Accent);
        }else{
        Row(info, "Discord · Web + WebSocket", Answer(a?.Discord), a?.Discord == true ? Accent : Soft);
        Row(info, L("YouTube · Web + metadata","YouTube · Сайт и метаданные"), Answer(a?.Youtube), a?.Youtube == true ? Accent : Soft);
        if(a?.YoutubeFailure is {} reason)Row(info,"YouTube",reason,Soft);
        }
        Row(info, L("HTTPS response", "Отклик HTTPS"), a?.Ms is int ms ? ms + L(" ms", " мс") : "—");
        if(!prefs.UseProxy)
            Text(info,TunnelLabel(displayedTunnel)+L(" · External route unverified"," · Внешний маршрут не проверен"),13,Soft);
        else ValidationStatus(info);
        if(prefs.UseProxy)RoutePanel(p);
        else if(!prefs.Smart&&!trialRunning)Text(p,L("Direct checks · Voice and playback unverified","Прямые проверки · Голос и видео не проверены"),13,Soft,false,true);
    }
}
