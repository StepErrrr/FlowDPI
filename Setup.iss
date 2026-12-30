#ifndef Payload
#define Payload "publish"
#endif
[Setup]
AppId=StepErrrr.FlowDPI
AppName=FlowDPI
AppVersion=0.1.0
AppPublisher=StepErrrr
DefaultDirName={localappdata}\Programs\FlowDPI
DefaultGroupName=FlowDPI
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=dist
OutputBaseFilename=FlowDPI-0.1.0-x64
SetupIconFile=Flow.ico
UninstallDisplayIcon={app}\FlowDPI.exe
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[CustomMessages]
en.Startup=Launch FlowDPI at sign-in
ru.Startup=Запускать FlowDPI при входе в Windows
en.Disclosure=Installs FlowDPI and .NET for this user. The optional packet engine is separate and requires administrator permission.
ru.Disclosure=FlowDPI и .NET устанавливаются для текущего пользователя. Дополнительный сетевой движок устанавливается отдельно и требует прав администратора.
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: "startup"; Description: "{cm:Startup}"; Flags: unchecked
[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion
[Icons]
Name: "{group}\FlowDPI"; Filename: "{app}\FlowDPI.exe"
Name: "{autodesktop}\FlowDPI"; Filename: "{app}\FlowDPI.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "FlowDPI"; ValueData: """{app}\FlowDPI.exe"""; Tasks: startup; Flags: uninsdeletevalue
[UninstallDelete]
Type: files; Name: "{localappdata}\StepErrrr\FlowDPI\profiles.db"
Type: files; Name: "{localappdata}\StepErrrr\FlowDPI\profiles.db-journal"
Type: dirifempty; Name: "{localappdata}\StepErrrr\FlowDPI"
[Code]
procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := ExpandConstant('{cm:Disclosure}');
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'FlowDPI');
end;
