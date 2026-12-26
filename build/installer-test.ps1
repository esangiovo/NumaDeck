# Installs, checks and uninstalls the program for real. Meant for the build machine, not for your own PC.
param([Parameter(Mandatory)][string]$Setup, [Parameter(Mandatory)][string]$Version)

$folder = Join-Path $env:ProgramFiles "NumaDeck"
$shortcut = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\NumaDeck.lnk"
$key = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8C0B7C2E-5D0B-4F0A-9D7E-6A3B1E5F2C41}_is1"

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

$uninstall = Start-Process "$folder\unins000.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART" -Wait -PassThru
Assert ($uninstall.ExitCode -eq 0) "uninstalls"
# The uninstaller finishes from a copy of itself.
for ($i = 0; $i -lt 20 -and (Test-Path "$folder\NumaDeck.exe"); $i++) { Start-Sleep 1 }
Assert (-not (Test-Path "$folder\NumaDeck.exe")) "program removed"
Assert (-not (Test-Path $shortcut)) "shortcut removed"
Assert (-not (Test-Path $key)) "gone from the list of apps"
