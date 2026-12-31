# Installs, checks and uninstalls the program for real. Meant for the build machine, not for your own PC.
param([Parameter(Mandatory)][string]$Setup, [Parameter(Mandatory)][string]$Version)

$folder = Join-Path $env:ProgramFiles "NumaDeck"
$shortcut = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\NumaDeck.lnk"
$key = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8C0B7C2E-5D0B-4F0A-9D7E-6A3B1E5F2C41}_is1"

$driverKey = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"

function Assert($condition, $text) {
    if (-not $condition) { throw "Failed: $text" }
    Write-Host "ok: $text"
}

$install = Start-Process $Setup "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=setup.log" -Wait -PassThru
if ($install.ExitCode) { Get-Content setup.log }
Assert ($install.ExitCode -eq 0) "installs"
Assert (Test-Path "$folder\NumaDeck.exe") "program in Program Files"
Assert (Test-Path $shortcut) "Start menu shortcut"
Assert ((Get-ItemProperty $key).DisplayVersion -eq $Version) "version in the list of apps"
Assert ((Get-ItemProperty $key).InstallLocation.TrimEnd("\") -eq $folder) "folder in the list of apps"
$test = Start-Process "$folder\NumaDeck.exe" "/selftest" -Wait -PassThru
Assert ($test.ExitCode -eq 0) "installed program runs"
Assert (Test-Path $driverKey) "installs the driver of the sensors"
# Ticked by itself only on some processors, and it depends on winget and on the internet: only told, never a failure.
$chosen = [bool](Select-String -Path setup.log -Pattern "InstallingCpuZ|winget install" -Quiet)
Write-Host "CPU-Z: chosen $chosen, installed $(Test-Path "$env:ProgramFiles\CPUID\CPU-Z")"
$sensors = Get-Content "$folder\selftest.txt" | Where-Object { $_ -like "sensors:*" }
Write-Host $sensors
Assert ($sensors -like "sensors: driver installed*") "program finds the driver"
Assert ($sensors -notlike "*PawnIO:*") "program opens the driver"

$uninstall = Start-Process "$folder\unins000.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART" -Wait -PassThru
Assert ($uninstall.ExitCode -eq 0) "uninstalls"
# The uninstaller finishes from a copy of itself.
for ($i = 0; $i -lt 20 -and (Test-Path "$folder\NumaDeck.exe"); $i++) { Start-Sleep 1 }
Assert (-not (Test-Path "$folder\NumaDeck.exe")) "program removed"
Assert (-not (Test-Path $shortcut)) "shortcut removed"
Assert (-not (Test-Path $key)) "gone from the list of apps"
Assert (Test-Path $driverKey) "driver stays for other programs"

# Without the option, the driver is left alone.
$command = (Get-ItemProperty $driverKey).UninstallString
Write-Host "driver: $command"
$removal = Start-Process ([regex]::Match($command, '^"?([^"]+?\.exe)').Groups[1].Value) "-uninstall -silent" -Wait -PassThru
Assert ($removal.ExitCode -eq 0 -and -not (Test-Path $driverKey)) "driver can be removed"
$install = Start-Process $Setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /MERGETASKS="!sensors,!cpuz"' -Wait -PassThru
Assert ($install.ExitCode -eq 0 -and -not (Test-Path $driverKey)) "installs without the driver"
$test = Start-Process "$folder\NumaDeck.exe" "/selftest" -Wait -PassThru
Assert ($test.ExitCode -eq 0) "runs without the driver"
Start-Process "$folder\unins000.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART" -Wait
