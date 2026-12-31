; Installer, made with Inno Setup 6 (https://jrsoftware.org/isinfo.php). Build it with build/installer.ps1.
; Needs /DVersion=x.y.z, /DProgram=path to NumaDeck.exe and /DDriver=path to the official PawnIO_setup.exe.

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
en.Temperature=Read the temperature of the processor and of the memory (installs the PawnIO driver)
pt.Temperature=Ler a temperatura do processador e da memória (instala o driver PawnIO)
en.CpuZ=Install CPU-Z, by CPUID, which reads the timings of the memory and, on Xeon processors, its temperature (accepts its license)
pt.CpuZ=Instalar o CPU-Z, da CPUID, que lê os timings da memória e, em processadores Xeon, a temperatura dela (aceita a licença dele)
en.InstallingCpuZ=Downloading and installing CPU-Z...
pt.InstallingCpuZ=Baixando e instalando o CPU-Z...
en.Sensors=Sensors:
pt.Sensors=Sensores:
en.InstallingDriver=Installing the PawnIO driver...
pt.InstallingDriver=Instalando o driver PawnIO...
en.DriverStays=The PawnIO driver stays installed, because other programs may use it. If you no longer need it, remove PawnIO in the Windows settings, under Apps.
pt.DriverStays=O driver PawnIO continua instalado, porque outros programas podem usá-lo. Se você não precisa mais dele, remova o PawnIO nas configurações do Windows, em Aplicativos.

[Tasks]
; Not offered to who already has the driver.
Name: "sensors"; Description: "{cm:Temperature}"; GroupDescription: "{cm:Sensors}"; Check: not HasDriver
; Downloaded by Windows itself (winget). Already ticked where only it reads the temperature of the memory.
Name: "cpuz"; Description: "{cm:CpuZ}"; GroupDescription: "{cm:Sensors}"; Check: not HasCpuZ and HidesRam
Name: "cpuzoptional"; Description: "{cm:CpuZ}"; GroupDescription: "{cm:Sensors}"; Check: not HasCpuZ and not HidesRam; Flags: unchecked
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Program}"; DestDir: "{app}"; DestName: "NumaDeck.exe"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY.md"; DestDir: "{app}\licenses"; DestName: "THIRD-PARTY.txt"; Flags: ignoreversion
Source: "..\src\NumaDeck\Hardware\Sensors\Modules\COPYING"; DestDir: "{app}\licenses"; DestName: "LGPL-2.1.txt"; Flags: ignoreversion
Source: "{#Driver}"; DestDir: "{tmp}"; DestName: "PawnIO_setup.exe"; Flags: deleteafterinstall; Tasks: sensors

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\NumaDeck.exe"; Comment: "{cm:Description}"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\NumaDeck.exe"; Comment: "{cm:Description}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\PawnIO_setup.exe"; Parameters: "-install -silent"; StatusMsg: "{cm:InstallingDriver}"; Flags: runhidden waituntilterminated; Tasks: sensors
; If it fails, for lack of internet or of winget, NumaDeck still offers it in the details of the memory.
Filename: "{cmd}"; Parameters: "/C winget install --id CPUID.CPU-Z -e --silent --disable-interactivity --accept-package-agreements --accept-source-agreements"; StatusMsg: "{cm:InstallingCpuZ}"; Flags: runhidden waituntilterminated; Tasks: cpuz cpuzoptional
Filename: "{app}\NumaDeck.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent runascurrentuser

[UninstallRun]
; The task that opens the program with Windows, if the user turned it on.
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /F /TN NumaDeck"; Flags: runhidden; RunOnceId: "StartupTask"

[UninstallDelete]
; Copy of CPU-Z that reads the memory sensors.
Type: filesandordirs; Name: "{app}\cpu-z"
; Left behind by automatic updates.
Type: files; Name: "{app}\NumaDeck.exe.old"
Type: files; Name: "{app}\NumaDeck.exe.new"

[Code]
function HasDriver: Boolean;
begin
  Result := RegKeyExists(HKLM64, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO')
    or RegKeyExists(HKLM32, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO');
end;

function HasCpuZ: Boolean;
begin
  Result := DirExists(ExpandConstant('{autopf64}\CPUID\CPU-Z')) or DirExists(ExpandConstant('{autopf32}\CPUID\CPU-Z'));
end;

// The same processors as MemoryControllers.cs.
function HidesRam: Boolean;
var
  Identifier: String;
begin
  Result := RegQueryStringValue(HKLM, 'HARDWARE\DESCRIPTION\System\CentralProcessor\0', 'Identifier', Identifier)
    and (Pos('Family 6 ', Identifier) > 0)
    and ((Pos('Model 45 ', Identifier) > 0) or (Pos('Model 62 ', Identifier) > 0) or (Pos('Model 63 ', Identifier) > 0)
      or (Pos('Model 79 ', Identifier) > 0) or (Pos('Model 106 ', Identifier) > 0) or (Pos('Model 143 ', Identifier) > 0)
      or (Pos('Model 207 ', Identifier) > 0));
end;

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
  if (CurUninstallStep = usDone) and not UninstallSilent and HasDriver then
    MsgBox(CustomMessage('DriverStays'), mbInformation, MB_OK);
end;
