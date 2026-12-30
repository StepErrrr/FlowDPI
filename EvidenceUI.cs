using System.Windows;
using System.Windows.Controls;
namespace Flow;

partial class Shell
{
    string RepairLabel(RepairCause cause)=>cause switch{
        RepairCause.ProcessLost=>L("Recovery · Process or proxy lost","Восстановление · Потеря процесса или прокси"),
        RepairCause.ServiceFailure=>L("Recovery · Repeated service failure","Восстановление · Повторный сбой сервиса"),
        _=>L("Rollback · Alternative failed","Откат · Сбой альтернативного профиля")
    };
    string TunnelLabel(TunnelState state)=>state switch{
        TunnelState.Detected=>L("VPN or tunnel detected","Обнаружен VPN или туннель"),
        TunnelState.NotDetected=>L("No tunnel detected","Туннель не обнаружен"),
        _=>L("Tunnel status unknown","Статус туннеля неизвестен")
    };
    void ValidationStatus(Panel info){
        var rows=prefs.Readings.Where(x=>x.Network==core.Id).ToArray();
        var shown=core.Last;
        var direct=shown!=null&&!measuredViaProxy&&core.Current==Plan.Direct?Answer(shown.Good):"—";
        var routed=core.VerifiedBrowser!=null&&core.Alive?Answer(true):shown!=null&&measuredViaProxy&&core.Current!=Plan.Direct&&proxy.Healthy()?Answer(core.Verified==Phase.Online):"—";
        Row(info,L("Current · Direct / SOCKS5","Сейчас · Напрямую / SOCKS5"),direct+"   /   "+routed);
        var last=rows.LastOrDefault(x=>x.Source==Origin.Benchmark);
        if(last!=null){
            var batch=rows.Where(x=>x.Run==last.Run&&x.Round>0).ToArray();
            string Ratio(string profile){
                var selected=batch.Where(x=>x.Profile==profile).ToArray();
                return selected.Length==0?"—":selected.Count(x=>x.Ok)+"/"+selected.Length;
            }
            Row(info,L("Direct / Standard / Compact8","Напрямую / Standard / Compact8"),Ratio("baseline")+"   /   "+Ratio("standard")+"   /   "+Ratio("compact8"));
        }
        var good=rows.LastOrDefault(x=>x.Ok&&(x.Source!=Origin.Benchmark||x.Round>0));
        if(good!=null)Row(info,L("Last successful test","Последний успешный тест"),good.Destination+" · "+good.At.ToLocalTime().ToString("dd.MM HH:mm:ss"));
        if(core.Current.Adapter==ByeDpi.Id&&browserTest==null){
            var choice=core.Selected switch{
                Choice.Known=>L("Previously verified","Ранее проверен"),
                Choice.Evidence=>L("Repeated gains","Повторное улучшение"),
                Choice.Repair=>L("Revalidated","Повторно проверен"),
                Choice.Rollback=>L("Restored","Восстановлен"),
                Choice.Alternative=>L("Last plan failed","Сбой прошлого профиля"),
                _=>L("Default","По умолчанию")
            };
            var h=prefs.History(core.Id,core.Current);
            Row(info,choice,L("Data support ","Достаточность данных ")+h.Weight.ToString("F2"));
        }
        Text(info,TunnelLabel(LinkCheck.State())+L(" · Outside VPN unverified"," · Выход вне VPN не подтверждён"),13,Soft);
        Text(info,L("DPI circumvention unverified","Обход DPI не подтверждён"),13,Soft,false,true);
    }
    Guid? selectedRun;
    void BenchmarkPanel(Panel card){
        var runs=prefs.Readings.Where(x=>x.Source==Origin.Benchmark&&x.Round>0).GroupBy(x=>x.Run).Reverse().ToArray();
        Text(card,L("Route comparison","Сравнение маршрутов"),18,Accent,true);
        if(runs.Length==0){
            Text(card,L("Choose Compare profiles on Home before starting the proxy.","До запуска прокси на главной нажмите «Сравнить профили»."),14,Soft);
            return;
        }
        int index=Math.Max(0,Array.FindIndex(runs,g=>g.Key==selectedRun));
        var pick=new ComboBox{ItemsSource=runs.Select(g=>g.First().At.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")+"   #"+g.First().Network[..6]+"   "+string.Join(" + ",g.Select(x=>x.Destination).Distinct().Where(x=>x!=Target.Control))).ToArray(),SelectedIndex=index,Height=31};
        pick.SelectionChanged+=(_,_)=>{if(pick.SelectedIndex>=0){selectedRun=runs[pick.SelectedIndex].Key;Draw();}};
        card.Children.Add(pick);
        var run=runs[index];
        string Name(string profile)=>profile=="baseline"?L("Direct","Напрямую"):profile;
        var stats=run.GroupBy(x=>x.Profile).ToDictionary(g=>g.Key,g=>Metrics.From(g));
        foreach(var (profile,m) in stats){
            string ms=L(" ms"," мс");
            Row(card,Name(profile)+" · "+m.Passed+"/"+m.Count+" · "+m.Rate.ToString("P0"),
                L("Median ","Медиана ")+(m.Median is double med?med.ToString("0.#")+ms:"—")+"   P95 "+(m.P95 is int tail?tail+ms:"—"));
            var bounds=m.Interval;
            Text(card,L("95% interval ","Интервал 95% ")+bounds.Low.ToString("P0")+"–"+bounds.High.ToString("P0")+
                L(" · Changes "," · Смены статуса ")+m.Changes+L(" · Timeouts "," · Тайм-ауты ")+m.Timeouts,13,Soft);
        }
        string Winner(Func<Metrics,double> score){
            var winners=stats.Where(x=>score(x.Value)==stats.Values.Max(score)).ToArray();
            return winners.Length==1?Name(winners[0].Key):L("Tie","Равенство");
        }
        Row(card,L("Most successful requests","Больше успешных запросов"),Winner(m=>m.Rate));
        Row(card,L("Most reliable","Самый стабильный"),Winner(m=>m.Rate*m.Stability));
        Row(card,L("Lowest observed median","Минимальная медиана"),stats.Values.All(m=>m.Passed>=3)?Winner(m=>-m.Median!.Value):"—");
        var improved=prefs.Log.Where(x=>x.Session==run.Key&&x.Result==Outcome.Improved).Select(x=>x.Profile).ToArray();
        Row(card,L("Access gain in this run","Улучшение доступа за сеанс"),improved.Length==0?L("Unverified","Не подтверждено"):string.Join(", ",improved));
        Text(card,L("Three rounds. P95 requires 20 successes. DPI circumvention unverified.","Три раунда. Для P95 нужно 20 успешных замеров. Обход DPI не подтверждён."),13,Soft);
    }
    void EvidencePanel(Panel card){
        var rows=prefs.Readings;
        Text(card,L("Test records","Результаты тестов")+" · "+rows.Count,18,Accent,true);
        Button(card,L("Export anonymized JSON","Экспорт без идентификаторов"),ExportEvidence).IsEnabled=rows.Count>0&&active==null;
        if(active!=null)Text(card,L("Stop monitoring to export.","Остановите мониторинг для экспорта."),13,Soft);
        string Mark(bool? value)=>value switch{true=>"✓",false=>"×",_=>"—"};
        foreach(var x in rows.AsEnumerable().Reverse().Take(21)){
            string profile=x.Profile=="baseline"?L("Direct","Напрямую"):x.Profile;
            if(x.Source==Origin.Benchmark&&x.Round==0)profile+=L(" · Warm-up"," · Прогрев");
            string state=x.Error switch{
                Failure.None=>"HTTP "+x.Http,
                Failure.Auth=>L("Authentication","Авторизация"),
                Failure.Denied=>L("Access denied","Доступ запрещён"),
                Failure.Server=>L("Server error","Ошибка сервера"),
                Failure.Redirect=>L("Redirect","Перенаправление"),
                Failure.AddressChanged=>L("Address changed","Смена адреса"),
                Failure.RouteLost=>L("Route lost","Маршрут потерян"),
                Failure.RateLimit=>L("Rate limit","Лимит запросов"),
                _=>x.Error.ToString().ToUpperInvariant()
            };
            if(x.Timeout)state=L("Timeout · ","Тайм-аут · ")+state;
            Row(card,x.At.ToLocalTime().ToString("dd.MM HH:mm:ss")+" · "+Validation.Host(x.Destination),state);
            Text(card,TunnelLabel(x.TunnelStatus)+" · "+(x.Outbound switch{
                SocketPath.Tunnel=>L("Tunnel interface","Интерфейс туннеля"),
                SocketPath.Other=>L("Other interface","Другой интерфейс"),
                SocketPath.Loopback=>"Loopback",
                _=>L("Unknown interface","Интерфейс неизвестен")
            }),13,Soft);
            Text(card,"#"+x.Network[..6]+"  "+profile+"  DNS "+Mark(x.Dns)+"  TCP "+Mark(x.Tcp)+"  TLS "+Mark(x.Tls)+"  "+x.Ms+L(" ms"," мс")+L(" · Support "," · Достаточность ")+x.Confidence.ToString("F2"),13,Soft);
        }
        Text(card,L("Up to 21 recent requests above. Session history below.","Показан максимум 21 запрос. Ниже — история сеансов."),13,Soft);
    }
    void ExportEvidence(){
        if(active!=null||prefs.Readings.Count==0)return;
        if(MessageBox.Show(L("Save local test results including services, configurations and timing? Network IDs and timestamps are excluded.",
            "Сохранить локальные результаты с названиями сервисов, профилями и задержками? Идентификаторы сетей и даты исключены."),Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        var picker=new Microsoft.Win32.SaveFileDialog{FileName="FlowDPI-tests.json",Filter="JSON|*.json",CreatePrompt=false};
        if(picker.ShowDialog(this)!=true||active!=null)return;
        try{
            var payload=Validation.Export(prefs.Readings);
            using var output=new FileStream(picker.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            output.Write(payload);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            MessageBox.Show(L("Choose a new file in a writable folder.","Выберите новое имя в доступной для записи папке."));
        }
    }
}
