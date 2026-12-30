#ifndef Payload
#define Payload "bin\smart"
#endif
[Setup]
AppId=StepErrrr.FlowDPI.Validation091
AppMutex=Local\FlowDPI.StepErrrr
AppName=FlowDPI 0.9.1 Validation
AppVersion=0.9.1
AppPublisher=StepErrrr
DefaultDirName={localappdata}\Programs\FlowDPI-0.9.1-Validation
DisableDirPage=yes
DefaultGroupName=FlowDPI 0.9.1 Validation
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=dist
OutputBaseFilename=FlowDPI-0.9.1-validation-setup-win-x64
SetupIconFile=Flow.ico
UninstallDisplayIcon={app}\FlowDPI\FlowDPI.exe
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[CustomMessages]
en.Startup=Launch FlowDPI at sign-in
ru.Startup=Запускать FlowDPI при входе в Windows
en.Disclosure=Per-user install with a private .NET runtime. No driver is installed by setup. Starting ALT12 requires separate approval.
ru.Disclosure=Установка для текущего пользователя с локальной средой .NET. Установщик не загружает драйвер. Для ALT12 потребуется отдельное подтверждение.
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: "startup"; Description: "{cm:Startup}"; Flags: unchecked
[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs
[Icons]
Name: "{group}\FlowDPI 0.9.1 Validation"; Filename: "{app}\FlowDPI\FlowDPI.exe"
Name: "{autodesktop}\FlowDPI 0.9.1 Validation"; Filename: "{app}\FlowDPI\FlowDPI.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "FlowDPI-091-Validation"; ValueData: """{app}\FlowDPI\FlowDPI.exe"""; Tasks: startup; Flags: uninsdeletevalue
[Code]
procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := ExpandConstant('{cm:Disclosure}');
end;


