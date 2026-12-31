using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Flow;

partial class Shell
{
    const string InstallKey=@"HKEY_CURRENT_USER\Software\StepErrrr\FlowDPI-Smart";
    static string? InstalledVersion=>Registry.GetValue(InstallKey,"Version",null)?.ToString();
    string? InstalledPath=>Registry.GetValue(InstallKey,"Path",null) as string;
    CancellationTokenSource? updateCancel;
    UpdateManifest.Offer? offer;
    internal string? PendingInstall {get;private set;}
    string? staged;
    Version? latest;
    string publicNotes="";
    string updateState="";
    int percent=-1;
    ProgressBar? progressBar;
    void UpdatesPanel(StackPanel s){
        Row(s,L("Running version","Запущенная версия"),UpdateManifest.Display,Accent);
        Row(s,L("Installed version","Установленная версия"),InstalledVersion??"—");
        Row(s,L("Latest stable on GitHub","Последняя стабильная на GitHub"),latest?.ToString()??"—");
        Text(s,"StepErrrr / FlowDPI   ·   "+(string.Equals(InstalledPath,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)?L("Installed","Установлено"):"Portable"),13,Soft);
        if(UpdateManifest.Pins().Length==0)
            Text(s,L("No signing key configured. Version checks only. Downloads and installation disabled.",
                "В сборке нет доверенного ключа. Можно проверить версию. Загрузка и установка обновлений заблокированы."),14,Soft);
        if(updateCancel!=null){
            progressBar=new ProgressBar{Minimum=0,Maximum=100,Height=7,Margin=new(0,16,0,10),Foreground=Accent,
                Value=Math.Max(0,percent),IsIndeterminate=percent<0&&Motion>0};
            s.Children.Add(progressBar);
            Button(s,L("Cancel","Отменить"),()=>updateCancel?.Cancel());
        }else{
            Button(s,L("Check for updates","Проверить обновления"),()=>Check(false),true);
            if(offer!=null){
                Text(s,L("Signed release notes","Подписанное описание выпуска")+"   /   "+offer.Version,17,Accent,true);
                Text(s,offer.Notes,14,Ink);
                if(staged==null)Button(s,L("Download installer","Скачать установщик"),()=>Check(true),true);
                else Button(s,L("Restart to update","Перезапустить для обновления"),ConfirmUpdate,true);
            }
        }
        if(offer==null&&publicNotes.Length>0){
            Text(s,L("GitHub notes · not signature verified","Описание с GitHub · подпись не проверена"),14,Soft,true);
            Text(s,publicNotes,13,Soft);
        }
        Text(s,updateState switch{
            "checking"=>L("Checking GitHub…","Проверяем GitHub…"),
            "current"=>L("No newer stable version listed.","Более новой стабильной версии нет."),
            "untrusted"=>L("Release listed but not authenticated.","Подлинность выпуска не подтверждена."),
            "download"=>L("Downloading and verifying…","Загрузка и проверка…"),
            "ready"=>L("SHA-256 verified. Disconnect before installing.","SHA-256 проверен. Перед установкой отключитесь."),
            "abort"=>L("Cancelled. The current version is unchanged.","Отменено. Текущая версия сохранена."),
            "error"=>L("Network or verification failure. Installation blocked.","Ошибка сети или проверки подлинности. Установка заблокирована."),
            _=>""
        },14,Soft);
    }
    void DiscardStage(){
        if(staged is string path)try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        staged=null;
    }
    internal static async Task<(Version version,UpdateManifest.Offer? verified,string notes)> Lookup(CancellationToken token){
        using var api=new HttpClient{Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=1_048_576};
        api.DefaultRequestHeaders.UserAgent.ParseAdd("FlowDPI/"+UpdateManifest.Display);
        using var j=JsonDocument.Parse(await api.GetByteArrayAsync("https://api.github.com/repos/StepErrrr/FlowDPI/releases/latest",token));
        var root=j.RootElement;
        string tag=root.GetProperty("tag_name").GetString()!;
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean()||
            !Version.TryParse(tag[1..],out var v)||v.Build<0||v.Revision!=-1||tag!="v"+v)throw new InvalidDataException();
        var pins=UpdateManifest.Pins();
        string notes=root.TryGetProperty("body",out var body)?body.GetString()??"":"";
        if(notes.Length>4096)notes=notes[..4096]+"…";
        if(!UpdateManifest.AboveInstalled(v,InstalledVersion)||pins.Length==0)return(v,null,notes);
        string url=$"https://github.com/StepErrrr/FlowDPI/releases/download/{tag}/FlowDPI-{v}-win-x64.json";
        using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=16384};
        var bytes=await client.GetByteArrayAsync(url,token);
        var signature=await client.GetByteArrayAsync(url+".sig",token);
        return (v,UpdateManifest.Authenticate(bytes,signature,pins,v),"");
    }
    async void Check(bool download){
        if(updateCancel!=null)return;
        using var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(4));
        updateCancel=cancel;percent=-1;progressBar=null;
        updateState=download?"download":"checking";
        DiscardStage();Draw();
        string? pending=null;
        try{
            var token=cancel.Token;
            if(!download){
                latest=null;offer=null;publicNotes="";
                (latest,offer,publicNotes)=await Lookup(token);
                updateState=offer!=null?"":UpdateManifest.AboveInstalled(latest,InstalledVersion)?"untrusted":"current";
                return;
            }
            if(offer==null||offer.Expires<=DateTimeOffset.UtcNow)throw new InvalidDataException();
            var dir=Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StepErrrr","FlowDPI-Living-Preview","Updates"));
            pending=Path.Combine(dir.FullName,Guid.NewGuid().ToString("N")+".exe");
            using var http=new HttpClient();
            using var response=await http.GetAsync(offer.Url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            await using var stream=await response.Content.ReadAsStreamAsync(token);
            await UpdateManifest.Stage(stream,response.Content.Headers.ContentLength,pending,offer.Hash,new Progress<int>(p=>{
                if(cancel!=updateCancel)return;
                percent=p;if(progressBar!=null&&p>=0){progressBar.IsIndeterminate=false;progressBar.Value=p;}
            }),token);
            token.ThrowIfCancellationRequested();
            staged=pending;pending=null;updateState="ready";
        }catch(OperationCanceledException){updateState="abort";}
        catch{offer=null;updateState="error";}
        finally{
            if(pending!=null){staged=pending;DiscardStage();}
            updateCancel=null;progressBar=null;if(!closing)Draw();
        }
    }
    bool SafeToInstall()=>active==null&&!trialRunning&&!trial.Blocked&&!proxy.Healthy()&&!trial.Healthy()&&phase==Phase.Off;
    async void ConfirmUpdate(){
        if(updateCancel!=null||staged==null||offer==null)return;
        if(!SafeToInstall()){
            MessageBox.Show(this,L("Disconnect and finish cleanup first.","Сначала отключитесь и дождитесь завершения очистки."),Title);return;
        }
        if(MessageBox.Show(this,L("Close FlowDPI, install for this account and restart? The portable copy stays unchanged.",
            "Закрыть FlowDPI, установить версию для текущей учётной записи и перезапустить? Переносная копия останется без изменений.")+
            "\nFlowDPI "+offer.Version,Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        updateCancel=cancel;percent=-1;updateState="checking";Draw();
        try{
            var fresh=await Lookup(cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            if(closing||!SafeToInstall()||fresh.verified!=offer)throw new InvalidDataException();
            PendingInstall=staged;Close();
        }catch{DiscardStage();offer=null;updateState="error";}
        finally{updateCancel=null;if(!closing&&PendingInstall==null)Draw();}
    }
}
