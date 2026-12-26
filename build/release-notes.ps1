# Prints the section of CHANGELOG.md for one version. Fails if there is none.
param([Parameter(Mandatory)][string]$Version)

$lines = Get-Content (Join-Path $PSScriptRoot "../CHANGELOG.md")
$start = [array]::IndexOf($lines, "## $Version")
if ($start -lt 0) { throw "CHANGELOG.md has no section for $Version" }
$notes = foreach ($line in $lines[($start + 1)..$lines.Count]) {
    if ($line -like "## *") { break }
    $line
}
($notes -join "`n").Trim()
