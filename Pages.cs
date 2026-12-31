using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Flow;

partial class Shell
{
    const string Startup = @"Software\Microsoft\Windows\CurrentVersion\Run";
    string update = "", notes = "";
    Uri? asset;
    string? digest;
    void Advanced(StackPanel p)
    {
        if(page==7){ManageApps(p);return;}
        var s = Card(p);
        var a = core.Last;
        switch (page)
        {
            case 1:
                Scan(s);
                Button(s, active == null ? L("Run direct checks", "Проверить напрямую") : ActionName, () => Toggle(true), true);
                Text(s, State + "   " + Note, 14, Soft);
                if(a!=null)Text(s,trialRunning?"Flowseal · "+Flowseal.ProfileId:measuredViaProxy?"SOCKS5 · "+proxy.Endpoint:L("Direct measurements","Прямые измерения"),14,Accent,true);
                AdapterStatus(s);
                ValidationStatus(s);
                if(lastBrowserCheck is {} check&&check.Network==core.Id){
                    Text(s,check.Browser+" · "+check.Profile+L(" · Last browser test"," · Последняя проверка браузера"),15,Accent,true);
                    Row(s,"Discord API / WebSocket",Answer(BrowserAnswer(1))+" / "+Answer(BrowserAnswer(2)));
                    Row(s,L("YouTube oEmbed / thumbnail","YouTube oEmbed / миниатюра"),Answer(BrowserAnswer(4))+" / "+Answer(BrowserAnswer(8)));
                }
                Text(s,L(".NET diagnostics · separate TLS client","Диагностика .NET · отдельный клиент TLS"),14,Soft);
                Text(s, "Discord", 19, Accent, true);
                Row(s, L("Local DNS","Локальный DNS"), Answer(a?.Dns));
                Row(s, "TCP 443   /   TLS", Answer(discord?.Tcp) + "   /   " + Answer(discord?.Tls));
                Row(s, L("Website", "Сайт"), Answer(a?.Site));
                Row(s, L("Gateway discovery API", "API адреса шлюза"), Answer(a?.Gateway));
                Row(s, "WebSocket · Hello", Answer(a?.Ws));
                Row(s,L("Desktop app","Клиент для ПК"),DesktopStatus);
                Row(s, L("Signed-in session", "Вход в приложение"), L("Not tested", "Не проверено"));
                Row(s,L("Voice signaling","Сигнализация голоса"),L("Not tested","Не проверено"));
                Row(s,"UDP",L("Disabled in SOCKS5","Выключен в SOCKS5"));
                Row(s, L("Voice · Packet loss", "Голос · Потери"), L("Not tested", "Не проверено"));
                Text(s,L("Independent media sample","Независимый тест медиаданных"),19,Accent,true);
                Row(s,L("MDN · MP4 · 32 KiB","MDN · MP4 · 32 КиБ"),Answer(media));
                Text(s, "YouTube", 19, Accent, true);
                Row(s, "DNS   /   CDN DNS", Answer(a?.TubeDns) + "   /   " + Answer(a?.CdnDns));
                Row(s, "TCP 443   /   TLS", Answer(youtube?.Tcp) + "   /   " + Answer(youtube?.Tls));
                Row(s, L("UDP · loopback only", "UDP · только локально"), Answer(udp));
                Row(s, "HTTP/3 · QUIC", quic == false ? L("Unconfirmed", "Не подтверждено") : Answer(quic));
                Row(s, L("Website", "Сайт"), Answer(a?.Tube));
                Row(s,"oEmbed API",Answer(a?.OEmbed));
                Row(s, L("Thumbnail CDN", "CDN миниатюр"), Answer(a?.Images));
                Row(s,"redirector.googlevideo.com",cdn is int code?"HTTP "+code:L("Unverified","Не подтверждено"));
                foreach(var edge in browsers){
                Row(s,edge.Id+L(" · Media buffer"," · Буфер видео"),edge.Buffered?L("Player buffered media","Плеер загрузил данные"):L("Unverified","Не подтверждено"));
                Row(s,edge.Id+L(" · Media playback"," · Воспроизведение"),edge.Video switch{
                    Playback.Playing=>L("Time advanced","Видео запущено"),
                    Playback.Sustained=>L("60 s observed","Проверено 60 с"),
                    Playback.Stalled=>L("Buffering over 30 s","Буферизация более 30 с"),
                    Playback.Error=>L("Player error","Ошибка плеера")+" "+edge.PlayerError,
                    _=>L("Not tested","Не проверено")
                });
                }
                Text(s,L("Errors 101 and 150 indicate an embed restriction. For a playback test open a browser from Applications, select Test YouTube playback and press Play. Results refer to the last player test only.",
                    "Коды 101 и 150 указывают на ограничение встраивания. Для проверки откройте браузер из раздела «Приложения», выберите «Тест видео YouTube» и включите ролик. Показан результат последнего теста плеера."),13,Soft);
                Text(s, L("HTTPS time includes connection setup. API access does not confirm an app session.", "Время HTTPS включает установку соединения. Ответ API не подтверждает вход в приложение."), 13, Soft);

                break;
            case 2:
                NetworkPanel(s);s=Card(p);
                Text(s, L("Local network profiles", "Локальные профили сетей"), 19, Accent, true);
                Text(s, L("Local history uses salted network IDs. Similar networks may share a profile.", "История привязана к локальному хешу сети. Похожие сети могут совпасть."), 14, Soft);
                foreach(var network in prefs.Log.AsEnumerable().Reverse().Select(x=>x.Id).Concat(prefs.Readings.Select(x=>x.Network)).Distinct())

                {
                    var group=prefs.Log.Where(x=>x.Id==network).Reverse().ToArray();
                    var best = group.FirstOrDefault(x=>x.Ok&&!x.Trial&&x.Affected!=null)??group.FirstOrDefault(x=>x.Ok&&!x.Trial);
                    s=Card(p);
                    Row(s, "#" + network[..6] + "  ·  " + (best == null ? "—" : ConfigName(best)), L("Success ", "Успех ") + group.Count(x => x.Ok) + "/" + group.Count());
                    foreach(var routePlan in new[]{Plan.Direct,Flowseal.Trial}){
                        var trend=core.HistoryFor(network,routePlan);
                        if(trend.Count==0)continue;
                        var pathName=routePlan==Plan.Direct?L("Direct","Напрямую"):routePlan.Profile;
                        Row(s,pathName+" · HTTPS",trend.MedianMs is int median?L("Median ","Медиана ")+median+L(" ms"," мс"):"—");
                        Text(s,L("Checks ","Проверок ")+trend.Count+L(" · failures "," · сбоев ")+trend.Failures+
                            L(" · transient "," · кратковременных ")+trend.Transient,13,Soft);
                    }
                    if (best != null)
                    {
                        var evidence = prefs.History(best.Id, best.Key);
                        Text(s, L("Last successful configuration", "Последняя успешная конфигурация") + " · " + evidence.Successes + "/" + evidence.Samples, 13, Soft);
                    }
                    foreach(var plan in group.Where(x=>x.Key.Adapter==ByeDpi.Id).Select(x=>x.Key).Distinct()){
                        var ev=prefs.History(network,plan);
                        var attempts=group.Where(x=>x.Key==plan).Take(24).ToArray();
                        var ms=attempts.Where(x=>x.Ok&&x.Ms!=null).Select(x=>x.Ms).Average();
                        Row(s,plan.Profile+" · "+ev.Score.ToString("F1"),ev.Successes+"/"+ev.Samples+" · "+(ms?.ToString("F0")??"—")+L(" ms"," мс"));
                        var last=attempts.FirstOrDefault(x=>x.Trial);
                        if(last!=null){
                            Text(s,last.StartFault==Fault.None?ResultLabel(last.Result):L("Startup failed · ","Ошибка запуска · ")+Explain(last.StartFault),14,Accent,true);
                            if(last.WorkingKiB!=null)Text(s,L("Direct ","Напрямую ")+(last.BaselineMs?.ToString()??"—")+" · SOCKS5 "+(last.Ms?.ToString()??"—")+L(" ms"," мс")+" · CPU "+last.CpuMs+L(" ms"," мс")+" · "+(last.WorkingKiB.Value/1024d).ToString("F1")+L(" MiB"," МиБ"),13,Soft);
                        }
                        Text(s,L("Timeouts ","Тайм-ауты ")+ev.Timeouts+L(" · Status changes "," · Смены статуса ")+ev.Changes+L(" · Improvements "," · Улучшения ")+ev.Gains,13,Soft);
                        Text(s,L("Data support ","Достаточность данных ")+ev.Weight.ToString("F2")+L(" · Failures "," · Сбои ")+(ev.Samples-ev.Successes),13,Soft);
                    }
                    if(active==null)Button(s,L("Delete network ","Удалить сеть ")+"#"+network[..6],()=>{
                        if(active==null&&MessageBox.Show(L("Delete its history?","Удалить историю этой сети?"),Title,MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                            prefs.Log.RemoveAll(x=>x.Id==network);prefs.Readings.RemoveAll(x=>x.Network==network);if(core.Id==network){core.Last=null;cdn=null;media=null;discord=youtube=null;udp=quic=null;}Save();Draw();
                        }
                    });

                }
                if (active == null) Button(p, L("Delete all profiles and history", "Удалить все профили и историю"), () =>
                {
                    if (MessageBox.Show(L("Clear local observations?", "Удалить локальную историю?"), Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    {
                        prefs.Log.Clear();prefs.Readings.Clear(); prefs.Salt = new Memory().Salt; core.Id = ""; core.Last = null; discord = youtube = null; udp=quic=null;cdn=null;media=null; Save(); Draw();
                    }
                });
                else Text(p, L("Stop monitoring to clear data.", "Для удаления остановите мониторинг."));
                break;
            case 3:
                BenchmarkPanel(s);
                EvidencePanel(s);
                if (prefs.Log.Count == 0&&prefs.Readings.Count==0) Text(s, L("No observations yet", "История пока пуста"));
                foreach (var x in prefs.Log.AsEnumerable().Reverse())
                {
                    if(x.Affected!=null&&x.Reason==RepairCause.Rollback)Text(s,L("Rollback · direct recheck","Откат · проверка прямого доступа"),14,Accent,true);
                    else if(x.Reason!=RepairCause.None)Text(s,RepairLabel(x.Reason),14,Accent,true);
                    var service = (x.Affected??x.Mask) switch { 1 => "Discord", 2 => "YouTube", _ => "Discord + YouTube" };
                    if(x.Ok&&x.Affected>0)service+=L(" · transient"," · кратковременный сбой");
                    Text(s, x.At.ToLocalTime().ToString("dd.MM.yyyy  HH:mm") + "    #" + x.Id[..6] + "    " + service, 13, Soft);
                    Row(s, ConfigName(x)+(x.Trial?L(" · Trial"," · Тест"):"")+(x.DurationMs is int duration?" · "+duration+L(" ms"," мс"):"") + (x.Recovery ? "   ↻" : ""), (x.Ok ? L("OK", "Успех") : L("Failed", "Сбой")) + "    " + (x.Ms?.ToString() ?? "—") + L(" ms", " мс"));
                }
                break;
            case 8:
                Row(s,"ALT12   /   Flowseal",AltStatus,Accent);
                Text(s,AltHint,14,Soft);
                var modes=Stack(s,true);
                Button(modes,L("Automatic","Авто"),()=>Choose(false,true),prefs.Smart).IsEnabled=active==null;
                Button(modes,L("Direct checks","Прямые проверки"),()=>Choose(false),!prefs.UseProxy&&!prefs.Smart).IsEnabled=active==null;
                s=Card(p);
                Text(s,L("Advanced settings","Расширенные настройки"),17,Accent,true);
                var directFirst=new CheckBox{Content=L("Check direct access before ALT12","Проверять прямой доступ перед ALT12"),IsChecked=prefs.PreferDirect,IsEnabled=active==null,Foreground=Ink,Margin=new(0,8,0,8)};
                directFirst.Click+=(_,_)=>{prefs.PreferDirect=directFirst.IsChecked==true;Save();Draw();};
                s.Children.Add(directFirst);
                Button(s,L("ByeDPI · manual · experimental","ByeDPI · вручную · эксперимент"),()=>{
                    page=0;Choose(true);
                },prefs.UseProxy).IsEnabled=active==null&&proxy.Detect()==Fault.None;
                s=Card(p);
                if(Flowseal.Installed){
#if NATIVE_KIT
                    Text(s,"Flowseal 2.0.0 · "+KitWorker.Label,17,Ink,true);
                    Text(s,AltStatus,14,Soft);
                    if(phase==Phase.Error||note=="ApprovalCancelled")Text(s,Note,14,Soft);
#else
                    Text(s,"Flowseal 2.0.0 · general",17,Ink,true);
#endif
                    Text(s,L("5 min · WinDivert · physical adapter · TCP/UDP including QUIC. May affect other apps. Stop before switching engines.",
                        "5 мин · WinDivert · физический адаптер · TCP/UDP и QUIC. Может затронуть другие приложения. Перед сменой движка остановите тест."),14,Soft);
                    if(trial.Archive!=null)Text(s,L("Verified package · ","Пакет проверен · ")+Path.GetFileName(trial.Archive),14,Accent);
                    else {
                        Text(s,PackageMessage(),14,Soft);
                        Text(s,L("Optional manual package","Пакет для ручного импорта")+" · "+Flowseal.PackageName+
                            "\nhttps://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0",13,Soft);
                    }
                    var actions=Stack(s,true);
                    bool idle=active==null&&!trial.Blocked&&core.Stage==Stage.Idle;
                    Button(actions,L("Import ZIP","Импорт ZIP"),PickArchive).IsEnabled=idle&&!kitSession;
                    if(trialRunning)Button(actions,ActionName,()=>Toggle());
                    else Button(actions,L("Start trial (UAC)","Начать тест (UAC)"),()=>RunTrial(false)).IsEnabled=idle&&trial.Archive!=null;
                    if(trialRunning&&trial.Healthy()){
                        var checks=Stack(s,true);
                        Button(checks,"YouTube · 60 "+L("s","с"),TrialVideo).IsEnabled=videoRoute==null;
                        Button(checks,"Discord Desktop",LaunchDiscord);
                        Button(checks,L("Check sockets","Проверить сокеты"),InspectDiscord);
                        Text(s,DesktopStatus,13,Soft);
                        Text(s,L("For voice, join a channel yourself and check both audio directions. UDP sockets alone cannot confirm voice or VPN independence.",
                            "Для проверки голоса войдите в канал и проверьте звук в обе стороны. UDP-сокеты не подтверждают голос или работу вне VPN."),13,Soft);
                    }
                    if(trialVideo!=Playback.Untested)Text(s,trialVideo switch{
                        Playback.Sustained=>L("YouTube · 60 s of player progress","YouTube · 60 с по таймеру плеера"),
                        Playback.Playing=>L("YouTube · playing","YouTube · воспроизведение"),
                        _=>L("YouTube · 60 s unconfirmed","YouTube · 60 с не подтверждены")
                    },14,Soft);
                    if(trialRunning||note=="trialDone"||phase==Phase.Error)Text(s,State+" · "+Note,14,Soft);
                    s=Card(p);
                }
                Text(s,L("Explicit local proxy","Локальный прокси"),17,Ink,true);
                Text(s,L("Select ByeDPI under Engines, then set SOCKS5 in the client. Other apps are unchanged. Any local user can access this unauthenticated port.",
                    "Выберите ByeDPI в разделе «Движки» и укажите SOCKS5 в клиенте. Другие приложения не переключаются. Порт доступен локальным пользователям без пароля."),14,Soft);
                var inputs=Stack(s,true);
                var address=new ComboBox{ItemsSource=new[]{"127.0.0.1","127.0.0.2"},SelectedItem=prefs.ProxyHost,Width=135,Height=32,Margin=new(0,0,8,0)};
                var port=new TextBox{Text=prefs.ProxyPort.ToString(),MaxLength=5,Width=68,Height=32,Padding=new(6),Margin=new(0,0,8,0)};
                System.Windows.Automation.AutomationProperties.SetName(port,L("Proxy port","Порт прокси"));
                System.Windows.Automation.AutomationProperties.SetName(address,L("Loopback address","Адрес loopback"));
                inputs.Children.Add(address);inputs.Children.Add(port);
                Button(inputs,L("Apply","Применить"),()=>{
                    if(active!=null)return;
                    if(!int.TryParse(port.Text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int n)||n is <1024 or >65535){
                        MessageBox.Show(L("Use a port from 1024 to 65535.","Введите порт от 1024 до 65535."));return;
                    }
                    var ep=new ProxyEndpoint((string)address.SelectedItem,n);
                    if(!ep.Available()){MessageBox.Show(Explain(Fault.Port));return;}
                    proxy.Configure(ep);prefs.ProxyHost=ep.Host;prefs.ProxyPort=ep.Port;Save();Draw();
                },true);
                inputs.IsEnabled=active==null;
                Text(s,L("Comparison targets · Always includes Microsoft","Адреса сравнения · Microsoft проверяется всегда"),14,Soft);
                var targets=new ComboBox{ItemsSource=new[]{"Discord + YouTube","Discord","YouTube"},SelectedIndex=(int)prefs.Scope,Height=30,IsEnabled=active==null};
                targets.SelectionChanged+=(_,_)=>{if(active==null&&targets.SelectedIndex>=0){prefs.Scope=(BenchSet)targets.SelectedIndex;Save();}};
                s.Children.Add(targets);
                Text(s,L("Only dedicated Edge and Chrome windows are managed. UDP is off. Stop monitoring to edit.","Доступны отдельные окна Edge и Chrome. UDP выключен. Для изменения остановите мониторинг."),13,Soft);
                break;
            case 4:
                Text(s, "Язык   /   Language", 16, Ink, true);
                var lang = Stack(s, true);
                foreach (var (id, name) in new[] { ("auto", "Windows"), ("ru", "Русский"), ("en", "English") })
                    Button(lang, name, () => { prefs.Language = id; Save(); Draw(); }, prefs.Language == id);
                Text(s, L("Appearance", "Оформление"), 16, Ink, true).Margin = new(0, 20, 0, 4);
                var themes = Stack(s, true);
                foreach (var (id, name) in new[] { (0, "Windows"), (1, L("Light", "Светлая")), (2, L("Dark", "Тёмная")) })
                    Button(themes, name, () => { prefs.Theme = id; Save(); Theme(); Draw(); }, prefs.Theme == id);
                s = Card(p);
                Text(s,L("Animation intensity","Интенсивность анимации"),16,Ink,true);
                var levels=Stack(s,true);
                foreach(var (level,label) in new[]{(1,L("Subtle","Умеренная")),(2,L("Full","Полная"))})
                    Button(levels,label,()=>{prefs.Motion=level;Save();Draw();},prefs.Motion==level).IsEnabled=!prefs.Still;
                void Option(string name, bool value, Action<bool> apply)
                {
                    var ck = new CheckBox { Content = name, IsChecked = value, Foreground = Ink, FontSize = 15, Margin = new(0, 9, 0, 9) };
                    ck.Click += (_, _) => { apply(ck.IsChecked == true); Save(); Draw(); }; s.Children.Add(ck);
                }
                Option(L("Opaque background", "Непрозрачный фон"), prefs.Opaque, v => { prefs.Opaque=v; Theme(); });
                Option(L("Reduce motion", "Уменьшить движение"), prefs.Still, v => prefs.Still = v);
                Option(L("Minimize to tray", "Сворачивать в трей"), prefs.Tray, v => prefs.Tray = v);
                const string startupName = "FlowDPI-Living-Preview";
                string command = "\"" + Environment.ProcessPath + "\"";
                Option(L("Launch at Windows sign-in", "Запускать при входе в Windows"), string.Equals(Registry.GetValue("HKEY_CURRENT_USER\\" + Startup, startupName, null) as string, command, StringComparison.OrdinalIgnoreCase), v =>
                {
                    using var k = Registry.CurrentUser.CreateSubKey(Startup);
                    if (v) k.SetValue(startupName, command);
                    else if (string.Equals(k.GetValue(startupName) as string, command, StringComparison.OrdinalIgnoreCase))
                        k.DeleteValue(startupName, false);
                });
                break;
            case 5:
                Row(s, L("Current version", "Версия"), "1.1.0 Living Preview");
                Text(s, "GitHub   ·   StepErrrr/FlowDPI", 14, Soft);
                if(string.IsNullOrEmpty(UpdateManifest.Pin))
                    Text(s,L("Updates disabled · no trusted publisher key","Обновления отключены · нет доверенного ключа издателя"),14,Soft);
                else if (update != "busy") Button(s, L("Check for updates", "Проверить обновления"), () => Update(false), true);
                Text(s, update switch
                {
                    "busy" => L("Please wait…", "Подождите…"),
                    "current" => L("Up to date", "Установлена последняя версия"),
                    "new" => L("New release", "Новая версия"),
                    "saved" => L("Verified and saved. Run manually to install.", "Файл проверен и сохранён. Запустите его вручную."),
                    "error" => L("Release unavailable or verification failed.", "Релиз недоступен или проверка не пройдена."),
                    _ => ""
                });
                if (update == "new" && asset != null) Button(s, L("Save verified installer", "Сохранить проверенный установщик"), () => Update(true));
                Text(s, notes, 14, Soft);
                break;
            default:
                Text(s, "FlowDPI    1.1.0 Living Preview", 23, Accent, true);
                Text(s, "Your network. Your flow.    © StepErrrr");
                Text(s,"ByeDPI v0.17.3 · SOCKS5 · TCP",16,Accent,true);
                Text(s, L("Zapret v72.13 remains blocked", "Zapret v72.13 заблокирован"), 17, Accent, true);
                Text(s, L("Build host · work\\z.zip · Microsoft Defender quarantine", "Компьютер сборки · work\\z.zip · карантин Microsoft Defender"), 14, Soft);
                Text(s, "Trojan:Win32/Suschil!rfn", 15, Ink, true);
                Text(s, L("Archive identity unconfirmed. Keep it quarantined. Wait for a reviewed release. Zapret and WinDivert are excluded.",
                "Подлинность архива не подтверждена. Оставьте его в карантине и дождитесь проверенной версии. Zapret и WinDivert исключены."), 14, Soft);
                AdapterStatus(s);
                Text(s, L("Third-party licenses", "Лицензии компонентов"), 17, Ink, true);
                var path = Path.Combine(AppContext.BaseDirectory, "THIRD_PARTY_NOTICES.md");
                if (File.Exists(path)) Text(s, File.ReadAllText(path), 13, Soft);
                break;
        }
    }
    string ResultLabel(Outcome value)=>value switch{
        Outcome.Improved=>L("Access improved in this trial","В этом тесте доступ улучшился"),
        Outcome.AlreadyDirect=>L("Already reachable directly","Доступно напрямую"),
        Outcome.Failed=>L("Proxy check failed","Сбой проверки прокси"),
        _=>L("No conclusive comparison","Недостаточно данных для сравнения")
    };
    string ConfigName(Observation x) => x.Key == Plan.Direct ? L("Direct", "Напрямую") : x.Key.Adapter + " · " + x.Key.Profile;
    BrowserRoute? videoRoute;
    Playback trialVideo;
    DiscordEvidence? desktop;
    string DesktopStatus=>desktop is {} d?
        L($"TCP via tunnel {d.Tunnel}, other {d.Other}, unknown {d.Unknown} · UDP sockets {d.Udp}",
          $"TCP через туннель {d.Tunnel}, другие {d.Other}, неизвестно {d.Unknown} · UDP-сокеты {d.Udp}"):
        L("Desktop route unverified","Маршрут клиента не проверен");
    void LaunchDiscord()
    {
        try{DiscordTrial.Launch(trial);}
        catch{MessageBox.Show(L("Unable to start a verified Discord installation.","Не удалось запустить проверенную установку Discord."));}
    }
    async void InspectDiscord()
    {
        var current=active;
        if(!trial.Healthy())return;
        try{
            var result=await Task.Run(DiscordTrial.Inspect);
            if(active==current&&trial.Healthy())desktop=result;
        }catch{if(active==current){desktop=null;MessageBox.Show(L("Open the signed Discord client and retry.","Откройте подписанный клиент Discord и повторите проверку."));}}
        Draw();
    }
    async void TrialVideo()
    {
        if(active==null||!trial.Healthy()||videoRoute!=null)return;
        using var route=videoRoute=new BrowserRoute(File.Exists(Applications.PathFor(BrowserId.Chrome))?BrowserId.Chrome:BrowserId.Edge);
        trialVideo=Playback.Untested;
        route.Changed+=()=>{trialVideo=route.Video;if(!closing)Draw();};
        try{await route.Run(proxy,Ru,active.Token,trial:trial);}
        catch(OperationCanceledException){}
        catch(EngineException){trialVideo=Playback.Error;}
        finally{videoRoute=null;if(!closing)Draw();}
    }
#if NATIVE_KIT
    internal void OpenKit(){
        kitSession=true;
        if(!trial.Discover(KitConsole.Archive))throw new EngineException(trial.PackageFault);
        page=8;
    }
#endif
    bool kitSession=false;
    string PackageMessage(){
#if NATIVE_KIT
        if(trial.PackageFault==Fault.Integrity)return L("Package damaged. Connect to verify and repair.","Пакет повреждён. Подключитесь для проверки и восстановления.");
        if(trial.PackageFault==Fault.Conflict)return L("Cannot access the Flowseal engine folder.","Нет доступа к папке движка Flowseal.");
#endif
        return L("ALT12 will be prepared automatically on connect.","ALT12 будет подготовлен автоматически при подключении.");
    }
    void PickArchive()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title=L("Select the Flowseal 2.0.0 release ZIP","Выберите ZIP из файлов релиза Flowseal 2.0.0"),Filter="Flowseal 2.0.0|*.zip",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true || active!=null)return;
        try{
#if NATIVE_KIT
            trial.Import(picker.FileName);

#else
            trial.Configure(picker.FileName);

#endif
            Draw();
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){
            System.Windows.MessageBox.Show(e is not (EngineException or InvalidDataException)
                ?L("Cannot read the ZIP or save it under LocalAppData.","Не удаётся прочитать ZIP или сохранить его в LocalAppData.")
                :L("Select zapret-discord-youtube-2.0.0.zip from the release assets on a local disk. Checksum or content mismatch.",
                   "Нужен файл релиза zapret-discord-youtube-2.0.0.zip на локальном диске. Не совпала контрольная сумма или содержимое."));
        }
    }
    async void RunTrial(bool smart)
    {
        if(smart&&(!prefs.Smart||kitSession))return;
        if(active!=null||trialRunning||trial.Blocked||!IsEnabled)return;
        using var c=active=new CancellationTokenSource();
        trialRunning=true;desktop=null;trialVideo=Playback.Untested;
        bool rollback=false,restored=false,observing=false,directOnly=false;
        if(!smart)core.ResetBudget();
        var network=core.Id;
        measuredViaProxy=false;
        async Task Observe(CancellationToken t){
            observing=true;
            int retries=0;
            while(true){
                var ok=await core.AltHealth(t);
                t.ThrowIfCancellationRequested();
                if(ok==false){Status(Phase.Stopping);rollback=true;return;}
                if(!trial.Healthy())throw new EngineException(Fault.Exited);
                bool partial=core.Last?.Partial==true;
                if(ok==true||partial)trial.Renew();
                if(ok==true)retries=0;
                Status(ok==true?Phase.Online:Phase.Limited,ok==true?"altMeasured":partial?"partial":"possible");
                int delay=ok==true?core.SmartDelay():Core.RetrySeconds(retries);
                if(ok!=true)retries=Math.Min(2,retries+1);
                await change.WaitAsync(TimeSpan.FromSeconds(delay),t);
            }
        }
        core.Last=null;
        Fault error=Fault.None;
        try{
            trial.SetState(AltState.Starting);
            Status(Phase.Initializing,"trial");

            if(smart){
                await Task.Run(()=>{
                    var link=LinkCheck.State();
                    if(link==TunnelState.Detected)throw new EngineException(Fault.Tunnel);
                    if(network.Length==0||prefs.Network()!=network||link!=TunnelState.NotDetected)
                        throw new EngineException(Fault.NetworkChanged);
                },c.Token).WaitAsync(TimeSpan.FromSeconds(5),c.Token);
                if(network!=core.Id)
                    throw new EngineException(Fault.NetworkChanged);
                BindSmartNetwork();
                if(prefs.PreferDirect&&!core.RecentDirectFailure()){
                    Status(Phase.Analyze);
                    var direct=await core.SmartMeasure(c.Token);
                    if(direct!=false){directOnly=true;restored=direct==true;return;}
                }
            }
#if NATIVE_KIT
            Status(Phase.Initializing,trial.Archive==null?"downloadAlt":"preparingAlt");
            await Task.Run(()=>trial.EnsurePackage(KitConsole.Archive,Flowseal.PackagePath,c.Token,Flowseal.FetchPackage),c.Token);
            c.Token.ThrowIfCancellationRequested();
            if(smart&&await Task.Run(prefs.Network,c.Token).WaitAsync(TimeSpan.FromSeconds(5),c.Token)!=network)
                throw new EngineException(Fault.NetworkChanged);
            Status(Phase.Initializing,"trial");
#endif
            try{await core.TrialRun(trial,c.Token,smart?Observe:null);}
            catch(EngineException ex) when(observing&&core.Stage==Stage.Idle&&!trial.Blocked&&ex.Kind is Fault.Worker or Fault.Exited){
                rollback=true;
            }
            if(smart&&!c.IsCancellationRequested&&(rollback||observing)){
                rollback=true;
                c.Token.ThrowIfCancellationRequested();
                core.MarkRollback();
                core.Last=null;
                Status(Phase.Analyze);
                restored=await core.SmartMeasure(c.Token,RepairCause.Rollback)==true;
            }
        }catch(OperationCanceledException){}
        catch(TimeoutException){error=Fault.Timeout;}
        catch(EngineException ex){error=ex.Kind;}
        catch(InvalidDataException){error=Fault.Integrity;}
        catch(UnauthorizedAccessException){error=Fault.Permissions;}
        catch(IOException){error=Fault.Permissions;}
        catch{error=Fault.Worker;}
        finally{
            core.GuardNetwork(null);
            if(!restored)core.Last=null;
            c.Cancel();videoRoute?.Dispose();
            active=null;trialRunning=false;
            if(trial.Blocked)error=Fault.Cleanup;
            trial.SetState(error is Fault.None or Fault.ApprovalCancelled?AltState.Stopped:AltState.Error);
            if(error==Fault.ApprovalCancelled)Status(Phase.Off,error.ToString());
            else if(error==Fault.None&&directOnly)Status(restored?Phase.Off:Phase.Limited,restored?"done":"possible");
            else if(error==Fault.None&&rollback)Status(restored?Phase.Off:Phase.Limited,restored?"done":"altRollback");
            else if(error==Fault.None)Status(Phase.Off,"trialDone");
            else Status(Phase.Error,error.ToString());
            if(smart&&error==Fault.None&&core.Stage==Stage.Idle&&!closing)RefreshNetwork();
        }
    }
    void AdapterStatus(Panel panel)
    {
        foreach (var (info, r) in core.Reports)
        {
            if(info.Id==Flowseal.Trial.Adapter){
                Row(panel,"Flowseal",trial.Blocked?Explain(Fault.Cleanup):trial.Archive==null?PackageMessage():AltStatus);
                if(trial.ExitCode is int code)Row(panel,L("Worker exit code","Код завершения процесса"),code.ToString());
                continue;
            }
            Row(panel, info.Id, r.Availability == Fault.None ? L("Available", "Доступен") :
                r.Availability == Fault.Quarantined ? L("Blocked", "Заблокирован") : L("Unavailable", "Недоступен"));
            if (r.Availability is not (Fault.None or Fault.Quarantined)) Text(panel, Explain(r.Availability), 13, Soft);
            if (info.RequiresDriver) Row(panel, L("Driver registration", "Регистрация драйвера"), r.DriverRegistered switch
            {
                true => L("Present", "Обнаружена"),
                false => L("Absent", "Отсутствует"),
                _ => "—"
            });
            if (info.RequiresDriver && r.DriverRegistered == true && !r.DriverReady) Text(panel, L("Driver readiness unconfirmed", "Готовность драйвера не подтверждена"), 13, Soft);
            if (r.Conflict) Text(panel, L("Other traffic filter detected", "Обнаружен другой фильтр трафика"));
        }
        Row(panel, L("Engine session", "Сеанс движка"), core.Stage switch
        {
            Stage.Initializing => L("Initializing", "Инициализация"),
            Stage.Checking => L("Verifying access", "Проверка доступа"),
            Stage.Active when core.Alive => L("Running", "Запущен"),
            Stage.Stopping => L("Stopping", "Остановка"),
            Stage.Idle => L("Not started", "Не запущен"),
            _ => L("Unconfirmed", "Не подтверждён")
        });
    }
    async void Update(bool download)
    {
        if(string.IsNullOrEmpty(UpdateManifest.Pin))return;
        update = "busy"; Draw();
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 150_000_000 };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("FlowDPI/1.0.0");
            if (!download)
            {
                asset = null; notes = "";
                using var j = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/StepErrrr/FlowDPI/releases/latest"));
                var root = j.RootElement;
                var v = Version.Parse(root.GetProperty("tag_name").GetString()!.TrimStart('v'));
                update = v > UpdateManifest.Current ? "new" : "current";
                if (update == "new")
                {
                    string url=$"https://github.com/StepErrrr/FlowDPI/releases/download/v{v}/FlowDPI-{v}-win-x64.json";
                    using var metadata=new HttpClient{Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=16384};
                    var manifest=await metadata.GetByteArrayAsync(url);
                    var signature=await metadata.GetByteArrayAsync(url+".sig");
                    (asset,digest)=UpdateManifest.Verify(manifest,signature,UpdateManifest.Pin,v);
                    notes=v.ToString();
                }
            }
            else
            {
                var dialog = new SaveFileDialog { FileName = "FlowDPI-Setup-x64.exe", Filter = "Windows (*.exe)|*.exe" };
                if (dialog.ShowDialog() != true) { update = "new"; return; }
                var bytes = await http.GetByteArrayAsync(asset);
                await UpdateManifest.SaveVerified(dialog.FileName,bytes,digest);
                update = "saved";
            }
        }
        catch { update = "error"; notes = ""; }
        finally { if (!closing) Draw(); }
    }
}
