# Builds artifacts/NumaDeck-Setup.exe from an already built NumaDeck.exe.
param([Parameter(Mandatory)][string]$Program, [Parameter(Mandatory)][string]$Version)

$folders = @("${env:ProgramFiles(x86)}\Inno Setup 6", "$env:ProgramFiles\Inno Setup 6", "$env:LOCALAPPDATA\Programs\Inno Setup 6")
$find = { $folders | ForEach-Object { Join-Path $_ "ISCC.exe" } | Where-Object { Test-Path $_ } | Select-Object -First 1 }
$compiler = & $find
if (-not $compiler -and $env:CI) {
    choco install innosetup --yes --no-progress
    $compiler = & $find
}
if (-not $compiler) { throw "Inno Setup 6 is needed: https://jrsoftware.org/isdl.php" }

# The official installer of the PawnIO driver goes inside ours. Its address and checksum are in PawnIoDriver.cs, which also installs it.
$source = Get-Content (Join-Path $PSScriptRoot "..\src\NumaDeck\Hardware\Sensors\PawnIoDriver.cs") -Raw
$url = [regex]::Match($source, 'Url = "([^"]+)"').Groups[1].Value
$checksum = [regex]::Match($source, 'Sha256 = "([0-9a-f]{64})"').Groups[1].Value
if (-not $url -or -not $checksum) { throw "The address or the checksum of the driver is missing" }
$driver = Join-Path ([IO.Path]::GetTempPath()) "PawnIO_setup-$($checksum.Substring(0, 8)).exe"
if (-not (Test-Path $driver)) { Invoke-WebRequest $url -OutFile $driver }
if ((Get-FileHash $driver -Algorithm SHA256).Hash -ne $checksum) {
    Remove-Item $driver
    throw "The driver that came is not the expected one"
}

$script = Join-Path $PSScriptRoot "..\installer\NumaDeck.iss"
& $compiler /Qp "/DVersion=$Version" "/DProgram=$((Resolve-Path $Program).Path)" "/DDriver=$driver" $script
if ($LASTEXITCODE) { throw "The installer was not built" }
