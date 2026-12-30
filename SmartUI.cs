using System.Windows;
using System.Windows.Controls;
namespace Flow;

partial class Shell
{
    readonly BrowserRoute[] browsers=[new(),new(BrowserId.Chrome)];
    readonly Dictionary<BrowserId,Task> runs=new();
    readonly Dictionary<BrowserId,bool> compatible=new();
    int compared;
    BrowserId? browserTest;
    (BrowserId Browser,string Network,string Profile,int Mask)? lastBrowserCheck;
    bool? BrowserAnswer(int bit)=>lastBrowserCheck is {} check&&check.Network==core.Id?(check.Mask&bit)!=0:null;
    void SetPowerBrowser(BrowserRoute app){
        if(active!=null)return;
        if(prefs.PowerBrowser==app.Id)prefs.PowerBrowser=null;
        else{
            if(MessageBox.Show(L("Use the power button to check Discord and YouTube, then open a temporary private window? Includes direct tests when no tunnel is detected. Stop closes its tabs. Temporary files may remain.",
                "Запускать проверку Discord и YouTube и приватное окно кнопкой питания? Без обнаруженного туннеля выполняются и прямые запросы. Остановка закроет вкладки. Возможны временные файлы."),
                app.Id.ToString(),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            prefs.PowerBrowser=app.Id;
        }
        Save();Draw();
    }
    void ChooseBrowser(BrowserRoute app){
        if(active!=null||!prefs.UseProxy||Applications.Mode(prefs,app.Id)!=RoutingMode.Enabled)return;
        if(MessageBox.Show(L("Compare public Discord and YouTube checks in temporary browser profiles, then open a private window? Includes direct tests when no tunnel is detected. Stopping closes its tabs. Temporary files may remain.",
            "Сравнить доступ к Discord и YouTube во временных профилях и открыть приватное окно? Если туннель не обнаружен, будут и прямые запросы. Остановка закроет вкладки. На диске могут остаться временные файлы."),
            app.Id.ToString(),MessageBoxButton.YesNo)!=MessageBoxResult.Yes||active!=null)return;
        Toggle(browser:app);
    }
    async Task BrowserSession(BrowserRoute app,CancellationToken t){
        async Task<bool> Check(bool baseline,CancellationToken token){
            using var test=new BrowserRoute(app.Id);
            await test.Run(proxy,Ru,token,checkOnly:true,services:true,baseline:baseline);
            if(!baseline){
                lastBrowserCheck=test.LastProof==RouteProof.Proxied&&test.ServiceMask is int mask&&prefs.Network()==core.Id
                    ?(app.Id,core.Id,core.Current.Profile,mask):null;
            }
            return test.ServicesPassed;
        }
        if(!await core.StartBrowser(app.Id,Check,t)){Status(Phase.Limited,"failed");return;}
        t.ThrowIfCancellationRequested();
        Status(Phase.Online,app.Id+" · "+core.Current.Profile+(core.RolledBack?L(" · Restored"," · Откат"):""));
        var run=runs[app.Id]=RunClient(app,false,t);
        while(!run.IsCompleted){
            if(await Task.WhenAny(run,Task.Delay(3000,t))==run)break;
            t.ThrowIfCancellationRequested();
            if(!proxy.Healthy()||prefs.Network()!=core.Id)throw new EngineException(Fault.Conflict);
        }
        await run;
        Status(app.LastProof==RouteProof.Proxied?Phase.Off:Phase.Limited,app.LastProof==RouteProof.Proxied?"":"failed");
    }
    bool Busy(BrowserRoute app)=>app.Running||runs.TryGetValue(app.Id,out var run)&&!run.IsCompleted;
    string RouteText(RouteProof proof)=>proof switch{
        RouteProof.Checking=>L("Checking…","Проверка…"),
        RouteProof.Proxied=>L("Check via SOCKS5","Запрос через SOCKS5"),
        RouteProof.Direct=>L("Direct request detected","Запрос в обход прокси"),
        RouteProof.Unknown=>L("Route unconfirmed","Маршрут не подтверждён"),
        RouteProof.Unavailable=>L("Unavailable or untrusted","Не прошёл проверку"),
        _=>L("No managed window","Нет отдельного окна")
    };
    void Launch(BrowserRoute app,bool test){
        bool CanRun()=>browserTest==null&&active!=null&&!active.IsCancellationRequested&&prefs.UseProxy&&proxy.Healthy()&&!Busy(app)&&Applications.Mode(prefs,app.Id)==RoutingMode.Enabled;
        if(!CanRun())return;
        if(!test&&MessageBox.Show(L("Open a separate private window? Stopping or restarting the proxy closes this window and its tabs. Temporary files can remain.",
            "Открыть отдельное приватное окно? Остановка или перезапуск прокси закроет это окно и его вкладки. На диске могут остаться временные файлы."),app.Id.ToString(),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(!CanRun())return;
        runs[app.Id]=RunClient(app,test,active!.Token);
        RefreshAfter(runs[app.Id]);
    }
    async Task RunClient(BrowserRoute app,bool test,CancellationToken cancel){
        await app.Run(proxy,Ru,cancel,test,core.Id,core.Current.Profile);
        if(!test&&app.LastProof==RouteProof.Proxied&&app.Video is Playback.Sustained or Playback.Stalled)
            core.RecordPlayback(app.Id,app.Video==Playback.Sustained);
        if(app.Remote is {Network.Length:16} r&&prefs.Network()==r.Network){
            prefs.Readings.Add(r with{Acknowledged=app.Acknowledged&&app.OwnedRequests>=2});
            Validation.Trim(prefs);
            Save();
        }
    }
    async void RefreshAfter(Task run){
        try{await run;}catch(Exception){if(!closing)MessageBox.Show(L("Browser launch failed","Не удалось запустить браузер"));}
        if(!closing)Draw();
    }
    async Task CloseApps(){
        foreach(var app in browsers)app.Dispose();
        await Task.WhenAll(runs.Values);
    }
    void SelectApp(){
        var picker=new Microsoft.Win32.OpenFileDialog{Filter=L("Applications","Приложения")+"|*.exe",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        if(Applications.Identify(picker.FileName) is not BrowserId id||!browsers[(int)id].Compatible()){
            MessageBox.Show(L("Unsupported file. Choose the signed Edge or Chrome executable in Program Files.",
                "Файл не поддерживается. Выберите подписанный EXE Edge или Chrome из Program Files."));return;
        }
        compatible[id]=true;
        if(Applications.Mode(prefs,id)==RoutingMode.Removed){Applications.Set(prefs,id,RoutingMode.Disabled);Save();}
        else MessageBox.Show(L("Already listed. Use the controls on its card.","Приложение уже в списке. Используйте кнопки на его карточке."),id.ToString());
        Draw();
    }
    void ManageApps(Panel p){
        var tools=new WrapPanel();p.Children.Add(tools);
        Button(tools,L("Add application","Добавить приложение"),SelectApp,true);
        Button(tools,L("Refresh","Обновить"),()=>{compatible.Clear();Draw();});
        Text(p,L("Only the dedicated window uses these settings. Start ByeDPI on Home, then test or open a browser. Test checks the local path twice. FlowDPI requests Discord over SOCKS5 and returns the status to the browser.",
            "Настройки действуют в отдельном окне. Включите ByeDPI на главной, затем проверьте или откройте браузер. Тест дважды проверяет локальный маршрут. FlowDPI запрашивает Discord через SOCKS5 и передаёт статус браузеру."),14,Soft);
        foreach(var app in browsers){
            var mode=Applications.Mode(prefs,app.Id);
            if(mode==RoutingMode.Removed)continue;
            bool enabled=mode==RoutingMode.Enabled;
            if(!compatible.TryGetValue(app.Id,out var valid))compatible[app.Id]=valid=app.Compatible();
            var card=Card(p,14);
            var state=!app.Installed?L("Missing","Не найден"):!valid?L("Unverified signature","Подпись не подтверждена"):
                enabled?L("Compatible · SOCKS5","Совместим · SOCKS5"):L("Compatible · Off","Совместим · Выключено");
            Row(card,app.Id==BrowserId.Edge?"Microsoft Edge":"Google Chrome",state,valid?Accent:Soft);
            Text(card,app.Executable,13,Soft);
            Row(card,L("Session","Сеанс"),RouteText(app.Proof==RouteProof.Proxied&&!proxy.Healthy()?RouteProof.Unknown:app.Proof));
            Row(card,L("Active proxy","Активный прокси"),app.Running&&proxy.Healthy()?proxy.Endpoint.ToString():"—");
            Row(card,L("Last test","Последний тест"),app.LastAt?.ToLocalTime().ToString("dd.MM HH:mm:ss")+"  "+(app.LastAt==null?"—":RouteText(app.LastProof)+" · "+app.LastMs+L(" ms"," мс")));
            if(app.Launched)Text(card,L("Launched · SOCKS5 configured","Запущен · SOCKS5 настроен")+(app.Reachable?L(" · Proxy ready"," · Прокси готов"):""),13,Soft);
            if(app.Remote is {} remote){
                Row(card,L("Discord · .NET relay","Discord · запрос .NET"),remote.Http is int code?"HTTP "+code:L("No response","Нет ответа"));
                Text(card,L("Verified local requests · ","Проверено локальных запросов · ")+app.OwnedRequests+(app.Acknowledged?L(" · Browser acknowledged"," · Браузер подтвердил получение"):L(" · No confirmation"," · Нет подтверждения")),13,Soft);
            }
            var source=app.Id==BrowserId.Edge?Origin.Edge:Origin.Chrome;
            var last=prefs.Readings.LastOrDefault(x=>x.Network==core.Id&&x.Source==source&&x.Ok&&x.Acknowledged==true);
            if(last!=null)Text(card,L("Last confirmed exchange · ","Подтверждённый обмен · ")+last.At.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),13,Soft);
            var verified=prefs.Log.LastOrDefault(x=>x.Id==core.Id&&x.Adapter=="browser."+app.Id&&x.Ok&&x.Profile!="baseline");
            if(verified!=null)Text(card,L("Last verified browser profile · ","Проверенный профиль браузера · ")+verified.Profile+" · "+verified.At.ToLocalTime().ToString("dd.MM HH:mm"),13,Soft);
            var buttons=new WrapPanel();card.Children.Add(buttons);
            if(browserTest==app.Id){
                Text(card,State+" · "+Note,13,Soft);
                if(core.VerifiedBrowser==app.Id&&core.Alive)
                    Text(card,L("Browser API and WebSocket verified. Playback checked separately.","API и WebSocket проверены в браузере. Воспроизведение проверяется отдельно."),13,Soft);
                Button(buttons,L("Stop","Остановить"),()=>Toggle());
                continue;
            }
            void Change(RoutingMode next){
                if(Busy(app))return;
                if(next==RoutingMode.Removed&&MessageBox.Show(L("Remove this routing profile?","Удалить профиль маршрутизации?"),app.Id.ToString(),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                Applications.Set(prefs,app.Id,next);Save();Draw();
            }
            if(Busy(app))Button(buttons,L("Close session","Закрыть сеанс"),app.Dispose);
            else{
                Button(buttons,enabled?L("Disable","Выключить"):L("Enable","Включить"),()=>Change(enabled?RoutingMode.Disabled:RoutingMode.Enabled),!enabled).IsEnabled=enabled||valid;
                if(enabled&&valid&&active==null&&prefs.UseProxy){
                    Button(buttons,L("Compare and open","Подобрать и открыть"),()=>ChooseBrowser(app),true);
                    bool chosen=prefs.PowerBrowser==app.Id;
                    Button(buttons,chosen?L("Unlink power button","Отвязать кнопку питания"):L("Use power button","На кнопку питания"),()=>SetPowerBrowser(app),chosen);
                }
                bool ready=browserTest==null&&enabled&&valid&&active!=null&&proxy.Healthy();
                Button(buttons,L("Test connection","Проверить"),()=>Launch(app,true)).IsEnabled=ready;
                Button(buttons,L("Open","Открыть"),()=>Launch(app,false),enabled).IsEnabled=ready;
                Button(buttons,L("Remove","Удалить"),()=>Change(RoutingMode.Removed)).IsEnabled=true;
            }
        }
        Text(p,L("ByeDPI applies to managed browser sessions. Windows proxy settings are unchanged.",
            "ByeDPI применяется к управляемым сеансам браузера. Настройки прокси Windows не меняются."),13,Soft);
    }
    void BindSmartNetwork(){
        var network=core.Id;
        core.GuardNetwork(()=>network==core.Id&&prefs.Network()==network&&LinkCheck.State()==TunnelState.NotDetected
#if NATIVE_KIT
            &&!KitSystem.Proxy()
#endif
        );
    }

    async Task<bool?> SmartRoute(CancellationToken t,bool fallback){
        var previous=core.Current;
        bool? result=false;
        if(!engineLost){
            try{result=await core.SmartMeasure(t);}
            catch(EngineException e) when(previous!=Plan.Direct&&e.Kind is Fault.Exited or Fault.Handshake){engineLost=true;}
            if(result!=false)return result==true;
        }
        bool canOffer=!fallback&&trial.Archive!=null&&!trial.Blocked;
        if(previous==Plan.Direct){
            if(canOffer&&core.Remembered(true)==Flowseal.Trial)return null;
            if(await core.SmartStart(t))return true;
        }else{
            await CloseApps();
            bool lost=engineLost;engineLost=false;
            if(core.Repairs==0&&await core.Repair(previous,lost,t))return true;
            await core.Stop();
        }
        if(canOffer&&core.Last is {Internet:true,DnsFailed:false,Outage:false})return null;
        return false;
    }

    async Task<bool> CheckRoute(CancellationToken t){
        var previous=core.Current;
        if(!engineLost){
            try{
                if(await core.Explicit(ByeDpi.Id,t))return true;
                if(core.Last is {Internet:false} or {DnsFailed:true} or {Outage:true})return false;
                previous=core.Current;
            }catch(EngineException e) when(e.Kind is Fault.Exited or Fault.Handshake&&previous!=Plan.Direct){engineLost=true;}
        }
        t.ThrowIfCancellationRequested();
        if(core.Repairs!=0||previous==Plan.Direct){
            if(engineLost)throw new EngineException(Fault.Exited);
            return false;
        }
        await CloseApps();
        if(core.Id!=prefs.Network())throw new EngineException(Fault.Conflict);
        bool lost=engineLost;engineLost=false;
        return await core.Repair(previous,lost,t);
    }
    void RoutePanel(Panel p){
        var box=Card(p,13);
        var actions=new WrapPanel();box.Children.Add(actions);
        Button(actions,Pages[7],()=>{page=7;Draw();},true);
        Button(actions,L("Compare profiles","Сравнить профили"),()=>Toggle(compare:true)).IsEnabled=active==null&&proxy.Detect()==Fault.None;
        Button(actions,L("Copy SOCKS5","Копировать SOCKS5"),()=>{
            try{System.Windows.Clipboard.SetText("socks5://"+proxy.Endpoint);}
            catch(COMException){MessageBox.Show(L("Clipboard busy","Буфер обмена занят"));}
        }).IsEnabled=proxy.Healthy();
        if(note=="compared"){
            var trials=prefs.Log.Where(x=>x.Trial&&x.Id==core.Id).TakeLast(2);
            foreach(var x in trials)Row(box,x.Profile!,ResultLabel(x.Result));
        }
        Text(box,proxy.Healthy()?L("Only browser control requests are verified. No system routing.",
            "Проверяются только контрольные запросы браузера. Системной маршрутизации нет."):
            L("Comparison sends direct and proxied requests. Start the proxy to open a browser.",
              "Сравнение отправляет запросы напрямую и через прокси. Для запуска браузера включите прокси."),13,Soft);
    }
}
