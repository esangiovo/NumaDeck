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

$script = Join-Path $PSScriptRoot "..\installer\NumaDeck.iss"
& $compiler /Qp "/DVersion=$Version" "/DProgram=$((Resolve-Path $Program).Path)" $script
if ($LASTEXITCODE) { throw "The installer was not built" }
