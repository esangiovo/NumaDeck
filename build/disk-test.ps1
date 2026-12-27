# Writes files while the program measures, and fails if the measurement does not say who wrote them.
param([Parameter(Mandatory)][string]$Program)

$least = 20MB

# With $flush the process itself writes to the disk; without it, Windows does it later, in the name of the System process.
function Test-Writer([string]$name, [bool]$flush) {
    $output = Join-Path ([IO.Path]::GetTempPath()) "NumaDeck-disk.txt"
    $target = Join-Path ([IO.Path]::GetTempPath()) "NumaDeck-disk.bin"
    $step = if ($flush) { '$file.Flush($true)' } else { 'Start-Sleep -Milliseconds 10' }
    $script = @'
$block = New-Object byte[] 1MB
$until = (Get-Date).AddSeconds(14)
$file = [IO.File]::Create('TARGET', 1MB)
while ((Get-Date) -lt $until) { if ($file.Position -ge 1GB) { $file.Position = 0 }; $file.Write($block, 0, 1MB); STEP }
$file.Close()
'@.Replace("TARGET", $target).Replace("STEP", $step)
    $writer = Start-Process powershell -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-Command", $script
    # A busy machine may take long to open PowerShell: only measure after the writing began.
    $limit = (Get-Date).AddSeconds(60)
    while (-not (Test-Path $target) -or (Get-Item $target).Length -lt 32MB) {
        if ((Get-Date) -gt $limit -or $writer.HasExited) { throw "The process that writes the file did not start" }
        Start-Sleep -Milliseconds 200
    }
    Start-Process $Program "/measure 5000 0" -Wait -RedirectStandardOutput $output
    $writer.WaitForExit()
    Remove-Item $target -ErrorAction Ignore

    $lines = Get-Content $output
    Write-Host "--- ${name}: disk, process, bytes read, bytes written (the writer is $($writer.Id))"
    $lines | Where-Object { $_ -match "^[dw] |^error" } | Write-Host
    $written = 0
    foreach ($line in $lines) {
        if ($line -match "^d \d+ $($writer.Id) \d+ (\d+)") { $written += [long]$Matches[1] }
    }
    if ($written -lt $least) { throw "Only $written bytes were attributed to the process that wrote the file" }
    if (-not ($lines -match "^n ")) { throw "The cores were not measured" }
}

Test-Writer "Direct writes" $true
Test-Writer "Late writes" $false
