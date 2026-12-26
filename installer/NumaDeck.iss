; Installer, made with Inno Setup 6 (https://jrsoftware.org/isinfo.php). Build it with build/installer.ps1.
; Needs /DVersion=x.y.z and /DProgram=path to NumaDeck.exe.

#define Name "NumaDeck"
#define Url "https://github.com/esangiovo/NumaDeck"

[Setup]
; Never change AppId: it is how Windows and the program recognize an existing installation (see Updates/Installation.cs).
AppId={{8C0B7C2E-5D0B-4F0A-9D7E-6A3B1E5F2C41}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=NumaDeck contributors
AppPublisherURL={#Url}
AppSupportURL={#Url}/issues
AppUpdatesURL={#Url}/releases
VersionInfoVersion={#Version}
DefaultDirName={autopf}\{#Name}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
; Windows 10 1903 is the first with .NET Framework 4.8 built in.
MinVersion=10.0.18362
; The program holds this mutex while it is open.
AppMutex=Global\NumaDeck_single
SetupIconFile=..\src\NumaDeck\NumaDeck.ico
UninstallDisplayIcon={app}\NumaDeck.exe
UninstallDisplayName={#Name}
LicenseFile=..\LICENSE
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\artifacts
OutputBaseFilename=NumaDeck-Setup

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
en.Description=Keeps games on one processor and everything else on the other
pt.Description=Deixa os jogos em um processador e o resto no outro
en.KeepSettings=Keep your NumaDeck settings and logs, for a future installation?
pt.KeepSettings=Manter os seus ajustes e registros do NumaDeck, para uma instalação futura?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Program}"; DestDir: "{app}"; DestName: "NumaDeck.exe"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\NumaDeck.exe"; Comment: "{cm:Description}"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\NumaDeck.exe"; Comment: "{cm:Description}"; Tasks: desktopicon

[Run]
Filename: "{app}\NumaDeck.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent runascurrentuser

[UninstallRun]
; The task that opens the program with Windows, if the user turned it on.
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /F /TN NumaDeck"; Flags: runhidden; RunOnceId: "StartupTask"

[UninstallDelete]
; Left behind by automatic updates.
Type: files; Name: "{app}\NumaDeck.exe.old"
Type: files; Name: "{app}\NumaDeck.exe.new"

[Code]
procedure DeleteData;
begin
  // Only what the program creates: the folder may have been chosen by the user and hold other files.
  DeleteFile(ExpandConstant('{app}\settings.ini'));
  DeleteFile(ExpandConstant('{app}\report.txt'));
  DeleteFile(ExpandConstant('{app}\selftest.txt'));
  DeleteFile(ExpandConstant('{app}\cpu-z.txt'));
  DeleteFile(ExpandConstant('{app}\process-lasso-backup.ini'));
  DeleteFile(ExpandConstant('{app}\original-power-plan.txt'));
  DeleteFile(ExpandConstant('{app}\original-gpu-preferences.txt'));
  DelTree(ExpandConstant('{app}\logs'), True, True, True);
  DelTree(ExpandConstant('{app}\crashes'), True, True, True);
  DelTree(ExpandConstant('{app}\images'), True, True, True);
  RemoveDir(ExpandConstant('{app}'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    if MsgBox(CustomMessage('KeepSettings'), mbConfirmation, MB_YESNO) = IDNO then
      DeleteData;
end;
