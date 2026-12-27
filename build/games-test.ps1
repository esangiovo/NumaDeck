# Writes what each store would write for an installed game and fails if the program does not find them all.
param([Parameter(Mandatory)][string]$Program)

$root = Join-Path ([IO.Path]::GetTempPath()) "NumaDeck-games"
Remove-Item $root -Recurse -Force -ErrorAction Ignore
$root = (New-Item $root -ItemType Directory).FullName
function New-Game($name) { (New-Item (Join-Path $root $name) -ItemType Directory -Force).FullName }
function Set-Key($path, $values) {
    New-Item $path -Force | Out-Null
    foreach ($name in $values.Keys) { Set-ItemProperty $path $name $values[$name] }
}

$software = "HKLM:\SOFTWARE\WOW6432Node"
$programs = "Microsoft\Windows\CurrentVersion\Uninstall"

$steam = New-Game "Steam"
Set-Key "$software\Valve\Steam" @{ InstallPath = $steam }
New-Item "$steam\steamapps\common\Steam game" -ItemType Directory -Force | Out-Null
'"AppState" { "appid" "10" "name" "Steam game" "StateFlags" "4" "installdir" "Steam game" }' | Set-Content "$steam\steamapps\appmanifest_10.acf"

$epic = "$env:ProgramData\Epic\EpicGamesLauncher\Data\Manifests"
New-Item $epic -ItemType Directory -Force | Out-Null
@{ DisplayName = "Epic game"; InstallLocation = (New-Game "Epic"); AppCategories = @("public", "games") } | ConvertTo-Json | Set-Content "$epic\test.item"

$riot = "$env:ProgramData\Riot Games\Metadata\test.live"
New-Item $riot -ItemType Directory -Force | Out-Null
"product_install_full_path: `"$((New-Game 'Riot game').Replace('\', '/'))`"" | Set-Content "$riot\test.live.product_settings.yaml"

Set-Key "$software\GOG.com\Games\1" @{ gameName = "GOG game"; path = (New-Game "GOG") }
Set-Key "$software\Ubisoft\Launcher\Installs\1" @{ InstallDir = (New-Game "Ubisoft game").Replace("\", "/") + "/" }
Set-Key "$software\Rockstar Games\Rockstar game" @{ InstallFolder = (New-Game "Rockstar") }
Set-Key "$software\$programs\test-ea" @{ DisplayName = "EA game"; Publisher = "Electronic Arts"; InstallLocation = (New-Game "EA") }
Set-Key "HKLM:\SOFTWARE\$programs\test-blizzard" @{ DisplayName = "Blizzard game"; Publisher = "Blizzard Entertainment"; InstallLocation = (New-Game "Blizzard") }
# PowerShell would take the slash of this name as another level.
$amazon = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("SOFTWARE\$programs\AmazonGames/test")
$amazon.SetValue("DisplayName", "Amazon game")
$amazon.SetValue("InstallLocation", (New-Game "Amazon"))
$amazon.Close()
$known = Join-Path (New-Game "Windows") "known.exe"
Copy-Item $Program $known
Set-Key "HKCU:\System\GameConfigStore\Children\test" @{ MatchedExeFullPath = $known }
$xbox = Join-Path (Split-Path $root -Qualifier) "XboxGames"
New-Item "$xbox\Xbox game\Content" -ItemType Directory -Force | Out-Null

$folder = New-Game "NumaDeck"
Copy-Item $Program $folder
$app = Start-Process (Join-Path $folder "NumaDeck.exe") "/tray" -PassThru
Start-Sleep 20
Stop-Process $app
$app.WaitForExit()

$settings = Get-Content (Join-Path $folder "settings.ini") -Encoding UTF8
$found = $settings[([array]::IndexOf($settings, "[found]") + 1)..($settings.Count - 1)]
$found | Write-Host
foreach ($name in "Steam", "Epic", "GOG", "Ubisoft", "Rockstar", "EA", "Blizzard", "Amazon", "Riot", "Xbox") {
    if (-not ($found -match "^waiting\|[^|]+\|$name game\|")) { throw "The $name game was not found" }
}
if (-not ($found -match "^waiting\|Windows\|NumaDeck\|")) { throw "The game that Windows remembers was not found" }
if ((Get-Content (Join-Path $folder "logs\*.log")) -match "^\S+\s+ERROR") { throw "The program logged an error" }
