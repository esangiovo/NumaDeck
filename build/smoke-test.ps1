# Opens the real program for a while and fails if it crashes, logs an error or closes by itself.
param([Parameter(Mandatory)][string]$Program)

$folder = Join-Path ([IO.Path]::GetTempPath()) "NumaDeck-smoke"
Remove-Item $folder -Recurse -Force -ErrorAction Ignore
New-Item $folder -ItemType Directory | Out-Null
Copy-Item $Program $folder
$exe = Join-Path $folder "NumaDeck.exe"

$test = Start-Process $exe "/selftest" -Wait -PassThru
Get-Content (Join-Path $folder "selftest.txt")
if ($test.ExitCode) { throw "Self test failed with $($test.ExitCode)" }

foreach ($arguments in @("/open"), @("/tray")) {
    Write-Host "--- $arguments"
    $app = Start-Process $exe $arguments -PassThru
    Start-Sleep 25
    $app.Refresh()
    if ($app.HasExited) { throw "The program closed by itself with $($app.ExitCode)" }
    Write-Host "Window: '$($app.MainWindowTitle)', $([math]::Round($app.WorkingSet64 / 1MB)) MB, $([math]::Round($app.TotalProcessorTime.TotalSeconds, 1)) s of CPU"
    if ($arguments -eq "/open") {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
        $image = New-Object Drawing.Bitmap $area.Width, $area.Height
        [Drawing.Graphics]::FromImage($image).CopyFromScreen(0, 0, 0, 0, $image.Size)
        $image.Save((Join-Path $PWD "screen.png"))
    }
    Stop-Process $app
    $app.WaitForExit()
}

$log = Get-ChildItem (Join-Path $folder "logs") -Filter *.log | Get-Content
$log
if (Test-Path (Join-Path $folder "crashes")) {
    Get-ChildItem (Join-Path $folder "crashes") | Get-Content
    throw "The program crashed"
}
if ($log -match "^\S+\s+ERROR") { throw "The program logged an error" }
