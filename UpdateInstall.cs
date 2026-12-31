using System.Windows;
using System.Diagnostics;
namespace Flow;

partial class Shell
{
    internal int InstallPending(){
        try{
            if(offer==null||!SafeToInstall()||offer.Expires<=DateTimeOffset.UtcNow||!UpdateManifest.AboveInstalled(offer.Version,InstalledVersion))
                throw new InvalidDataException();
            // Hold the checked file against replacement until the installer has exited.
            using(var file=new FileStream(PendingInstall!,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if("sha256:"+Convert.ToHexStringLower(SHA256.HashData(file))!=offer.Hash)throw new InvalidDataException();
                using var process=Process.Start(new ProcessStartInfo(PendingInstall!,"/SILENT /NORESTART /SP-"){
                    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(PendingInstall!)!})!;
                process.WaitForExit();
                if(process.ExitCode!=0)throw new IOException();
            }
            var expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","FlowDPI-Smart","versions",offer.Version.ToString(),"FlowDPI.exe");
            if(!string.Equals(expected,InstalledPath,StringComparison.OrdinalIgnoreCase)||
                FileVersionInfo.GetVersionInfo(expected).ProductVersion!=offer.Version.ToString())throw new InvalidDataException();
            Process.Start(new ProcessStartInfo(expected){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(expected)!});
            return 0;
        }catch{
            MessageBox.Show(L("Update or restart failed. Open the previous executable. Profiles and logs were retained.",
                "Сбой обновления или перезапуска. Откройте прежний файл программы. Профили и журналы сохранены.")+"\n"+Environment.ProcessPath,"FlowDPI");
            return 1;
        }finally{DiscardStage();}
    }
}
