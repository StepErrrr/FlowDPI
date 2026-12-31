#ifndef Payload
#define Payload "portable\FlowDPI"
#endif
#ifndef Build
#define Build "1.1.0-smart.1"
#endif
#ifndef Numeric
#define Numeric "1.1.0.1"
#endif
#ifdef QA
#define Product "FlowDPI-Smart-QA"
#else
#define Product "FlowDPI-Smart"
#endif
#define Bin "{app}\versions\" + Build
[Setup]
#ifdef QA
CreateUninstallRegKey=no
UsePreviousAppDir=no
UsePreviousTasks=no
UsePreviousLanguage=no
#endif
AppId=StepErrrr.{#Product}
AppMutex=Local\FlowDPI.StepErrrr
AppName={#Product}
AppPublisher=StepErrrr
AppVersion={#Build}
VersionInfoVersion={#Numeric}
DefaultDirName={localappdata}\Programs\{#Product}
DisableDirPage=yes
DefaultGroupName={#Product}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=dist
OutputBaseFilename=FlowDPI-{#Build}-x64
SetupIconFile=Flow.ico
UninstallDisplayIcon={#Bin}\FlowDPI.exe
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no
DisableWelcomePage=no
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[CustomMessages]
en.Disclosure=Installs for this user with a private .NET runtime. No drivers are installed. ALT12 requires separate approval.
ru.Disclosure=Установка для текущего пользователя со встроенной средой .NET. Для запуска драйвера ALT12 потребуется отдельное согласие.
en.Blocked=This version is already installed or older. No files have been changed.
ru.Blocked=Эта или более новая версия уже установлена. Файлы не изменены.
en.Recover=Setup did not finish. Open the previous version from the Start menu if installed. Your profiles are preserved.
ru.Recover=Установка не завершена. Если была установлена предыдущая версия, откройте её из меню «Пуск». Профили сохранены.
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"
[Files]
Source: "{#Payload}\*"; DestDir: "{#Bin}"; Excludes: "*.pdb,MANIFEST.sha256"; Flags: recursesubdirs ignoreversion
Source: "{#Payload}\MANIFEST.sha256"; DestDir: "{#Bin}"; Flags: ignoreversion; AfterInstall: VerifyImage
#ifdef Interrupt
Source: "{#Payload}\MANIFEST.sha256"; DestDir: "{#Bin}"; DestName: "qa-interruption"; Flags: ignoreversion; AfterInstall: InterruptTrial
#endif
#ifdef QA
[Icons]
Name: "{app}\Shortcuts\Start"; Filename: "{#Bin}\FlowDPI.exe"
Name: "{app}\Shortcuts\Desktop"; Filename: "{#Bin}\FlowDPI.exe"; Tasks: desktopicon
#else
[Icons]
Name: "{group}\{#Product}"; Filename: "{#Bin}\FlowDPI.exe"; WorkingDir: "{#Bin}"
Name: "{autodesktop}\{#Product}"; Filename: "{#Bin}\FlowDPI.exe"; WorkingDir: "{#Bin}"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\StepErrrr\{#Product}"; ValueType: string; ValueName: "Version"; ValueData: "{#Numeric}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\StepErrrr\{#Product}"; ValueType: string; ValueName: "Path"; ValueData: "{#Bin}\FlowDPI.exe"; Flags: uninsdeletevalue
[Run]
Filename: "{#Bin}\FlowDPI.exe"; Description: "{cm:LaunchProgram,FlowDPI}"; Flags: postinstall nowait skipifsilent
#endif
[Code]
var
  Installing, Completed: Boolean;
  Previous, Startup: String;
const
  Key = 'Software\StepErrrr\{#Product}';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunName = 'FlowDPI-Living-Preview';
#ifdef Interrupt
procedure InterruptTrial;
begin
  RaiseException('Controlled QA interruption before activation');
end;
#endif
procedure VerifyImage;
var
  Lines: TArrayOfString;
  Base, Name: String;
  I: Integer;
begin
  Base := ExpandConstant('{#Bin}\');
  if not LoadStringsFromFile(Base+'MANIFEST.sha256', Lines) or (GetArrayLength(Lines)=0) then
    RaiseException('Missing SHA-256 manifest');
  for I:=0 to GetArrayLength(Lines)-1 do begin
    Name:=Copy(Lines[I],67,Length(Lines[I]));
    if (Name='') or (Pos('..',Name)>0) or (Pos(':',Name)>0) or
       (CompareText(GetSHA256OfFile(Base+Name),Copy(Lines[I],1,64))<>0) then
      RaiseException('SHA-256 mismatch: '+Name);
  end;
end;
procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := ExpandConstant('{cm:Disclosure}');
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Old: String;
  A,B: Int64;
begin
  Result := '';
#ifndef QA
  if RegQueryStringValue(HKCU, Key, 'Version', Old) then begin
    if not StrToVersion(Old, A) or not StrToVersion('{#Numeric}', B) or (ComparePackedVersion(A,B) >= 0) then
      Result := ExpandConstant('{cm:Blocked}');
    RegQueryStringValue(HKCU, Key, 'Path', Previous);
  end;
#endif
end;
procedure CurStepChanged(Step: TSetupStep);
begin
  if Step=ssInstall then Installing:=True;
  if Step=ssPostInstall then begin
    Completed:=True;
#ifndef QA
    if (Previous<>'') and RegQueryStringValue(HKCU, RunKey, RunName, Startup) and
       (CompareText(Startup, '"'+Previous+'"')=0) then
      RegWriteStringValue(HKCU, RunKey, RunName, ExpandConstant('"{#Bin}\FlowDPI.exe"'));
#endif
  end;
end;
procedure DeinitializeSetup;
begin
  if Installing and not Completed and not WizardSilent then
    MsgBox(ExpandConstant('{cm:Recover}'), mbError, MB_OK);
end;
#ifndef QA
procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if (Step=usUninstall) and RegQueryStringValue(HKCU, Key, 'Path', Previous)
     and RegQueryStringValue(HKCU, RunKey, RunName, Startup)
     and (CompareText(Startup, '"'+Previous+'"')=0) then RegDeleteValue(HKCU, RunKey, RunName);
end;
#endif
