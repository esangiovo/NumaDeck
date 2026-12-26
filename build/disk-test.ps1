# Writes a file while the program measures, and fails if the measurement does not say who wrote it.
param([Parameter(Mandatory)][string]$Program)

$output = Join-Path ([IO.Path]::GetTempPath()) "NumaDeck-disk.txt"
$target = Join-Path ([IO.Path]::GetTempPath()) "NumaDeck-disk.bin"
$least = 20MB
$writer = Start-Process powershell -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-Command", @"
`$block = New-Object byte[] 1MB
`$until = (Get-Date).AddSeconds(12)
`$file = [IO.File]::Create('$target', 1MB)
while ((Get-Date) -lt `$until) { if (`$file.Position -ge 256MB) { `$file.Position = 0 }; `$file.Write(`$block, 0, 1MB); `$file.Flush(`$true) }
`$file.Close()
"@
Start-Sleep 3
Start-Process $Program "/measure 4000 0" -Wait -RedirectStandardOutput $output
$writer.WaitForExit()
Remove-Item $target -ErrorAction Ignore

$lines = Get-Content $output
Write-Host "Disk lines: disk, process, bytes read, bytes written (the writer is $($writer.Id))"
$lines | Where-Object { $_ -match "^[dw] |^error" }
Write-Host "$(($lines | Where-Object { $_ -match '^n ' }).Count) lines of cores"
$written = 0
foreach ($line in $lines) {
    if ($line -match "^d \d+ $($writer.Id) \d+ (\d+)") { $written += [long]$Matches[1] }
}
if ($written -lt $least) { throw "Only $written bytes were attributed to the process that wrote the file" }
if (-not ($lines -match "^n ")) { throw "The cores were not measured" }
