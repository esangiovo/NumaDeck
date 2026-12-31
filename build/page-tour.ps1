# Clicks through the pages of the open program, like a person would, and saves a picture of each one in "screens".
param([Parameter(Mandatory)][Diagnostics.Process]$App)

Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Native -Name Mouse -MemberDefinition @"
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint x, uint y, uint data, System.IntPtr extra);
"@
New-Item screens -ItemType Directory -Force | Out-Null
$window = [Windows.Automation.AutomationElement]::FromHandle($App.MainWindowHandle)

function Click($x, $y) {
    [Windows.Forms.Cursor]::Position = New-Object Drawing.Point ([int]$x), ([int]$y)
    [Native.Mouse]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [Native.Mouse]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
}

function Save($name) {
    $App.Refresh()
    if ($App.HasExited) { throw "The program closed on page $name" }
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object Drawing.Bitmap $area.Width, $area.Height
    [Drawing.Graphics]::FromImage($image).CopyFromScreen(0, 0, 0, 0, $image.Size)
    $image.Save((Join-Path $PWD "screens\$name.png"))
    # The texts on the page, so the log alone tells whether it worked.
    $texts = $window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) |
        Where-Object { -not $_.Current.IsOffscreen -and $_.Current.Name } | ForEach-Object { $_.Current.Name -replace "\s+", " " }
    Write-Host "[$name] $(($texts | Select-Object -First 90) -join " | ")"
}

function FindButton($name) {
    $condition = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), $name
    foreach ($found in $window.FindAll([Windows.Automation.TreeScope]::Descendants, $condition)) {
        $box = $found.Current.BoundingRectangle
        if (-not $found.Current.IsOffscreen -and $box.Width -gt 0) { return $box }
    }
}

function ClickButton($name) {
    $box = FindButton $name
    if (-not $box) { throw "Button not found: $name" }
    Click ($box.X + $box.Width / 2) ($box.Y + $box.Height / 2)
}

function OpenPage($page, $name) {
    $origin = $script:menu
    # The same arithmetic as SideNav.ItemBounds.
    $step = [math]::Min(70, [math]::Floor(($origin.Height - 78 - 34) / $names.Count))
    Click ($origin.X + $origin.Width / 2) ($origin.Y + 78 + $step * $page + $step / 2)
    Start-Sleep 5
    Save $name
}

# The menu is drawn by the program; it is the narrow control at the left edge.
$all = $window.FindAll([Windows.Automation.TreeScope]::Children, [Windows.Automation.Condition]::TrueCondition)
$script:menu = ($all | ForEach-Object { $_.Current.BoundingRectangle } | Where-Object { $_.Width -lt 150 -and $_.Height -gt 400 } | Select-Object -First 1)
if (-not $script:menu.Height) { throw "Menu not found" }

$names = "map", "processes", "memory", "disk", "rules", "log", "settings", "about"
for ($i = 0; $i -lt $names.Count; $i++) { OpenPage $i $names[$i] }
OpenPage 6 "settings"
ClickButton "Games"
Start-Sleep 2
Save "settings-games"
OpenPage 3 "disk"
ClickButton "Analyze C:"
Start-Sleep 20
$App.Refresh()
Write-Host "20 s reading C:, $([math]::Round($App.TotalProcessorTime.TotalSeconds, 1)) s of CPU since it opened"
Save "disk-reading"
ClickButton "Cancel"
# It stops between two files, and this machine can take long to answer about one.
for ($i = 0; $i -lt 60 -and (FindButton "Cancel"); $i++) { Start-Sleep 1 }
if (FindButton "Cancel") { throw "The reading did not stop" }
Write-Host "Stopped after $i s"
Save "disk-canceled"

# The build machine takes many minutes to read C:, so the complete reading uses D:, the second card on the left.
$tab = FindButton "Folders"
Click ($tab.X - 100) ($tab.Y + 102 + 30)
Start-Sleep 1
ClickButton "Analyze D:"
$watch = [Diagnostics.Stopwatch]::StartNew()
while (-not (FindButton "Show D:")) {
    if ($watch.Elapsed.TotalMinutes -gt 4) { throw "Reading the drive did not finish" }
    Start-Sleep 2
}
Write-Host "D: read in $([int]$watch.Elapsed.TotalSeconds) s"
Start-Sleep 2
Save "disk-folders"
foreach ($tab in "Programs", "Largest files", "Cleanup") {
    ClickButton $tab
    Start-Sleep 15
    Save ("disk-" + $tab.ToLower().Replace(" ", "-"))
}
