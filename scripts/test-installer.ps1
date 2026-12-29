# Installs the x64 build in silence, checks that the window opens and stays open, and uninstalls it. Meant for a clean machine: it removes an installed Distrodeck.
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."
$folder = "$env:LOCALAPPDATA/Programs/Distrodeck"

function Invoke-Setup([string]$Path) {
    $process = Start-Process $Path -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "$Path ended with $($process.ExitCode)" }
}

Invoke-Setup (Resolve-Path "dist/Distrodeck-$Version-x64-setup.exe").Path
$installed = (Get-Item "$folder/Distrodeck.exe").VersionInfo.ProductVersion
if (-not $installed.StartsWith($Version)) { throw "Installed version is $installed" }
if (-not (Test-Path "$env:APPDATA/Microsoft/Windows/Start Menu/Programs/Distrodeck.lnk")) { throw 'No shortcut in the Start menu' }

foreach ($file in 'LICENSE', 'licenses/README.txt', 'licenses/CommunityToolkit.Mvvm/License.md', 'licenses/Microsoft.NETCore.App.Runtime.win-x64/THIRD-PARTY-NOTICES.TXT') {
    if (-not (Test-Path "$folder/$file")) { throw "Missing $file" }
}

# A running process is not enough: it may be there without a window, or only showing why it could not start.
function Wait-AnyWindow([Diagnostics.Process]$Process) {
    # The first start is slow while Windows checks the new files.
    for ($i = 0; $i -lt 60 -and -not $Process.HasExited -and -not $Process.MainWindowTitle; $i++) { Start-Sleep 1; $Process.Refresh() }
}

function Assert-Window([Diagnostics.Process]$Process) {
    $Process.Refresh()
    if ($Process.HasExited) { throw "The app closed with $($Process.ExitCode)" }
    if ($Process.MainWindowTitle -ne 'Distrodeck') { throw "The window did not open. Title found: '$($Process.MainWindowTitle)'" }
}

$app = Start-Process "$folder/Distrodeck.exe" -PassThru
Wait-AnyWindow $app
Start-Sleep 5
Assert-Window $app
$second = Start-Process "$folder/Distrodeck.exe" -PassThru
if (-not $second.WaitForExit(15000)) { throw 'A second copy stayed open' }
Start-Sleep 3
Assert-Window $app
Stop-Process $app
$app.WaitForExit()

# A failure to start must be shown and end the app: here, settings that cannot be read.
$settings = "$env:APPDATA/Distrodeck/settings.json"
$lock = [IO.File]::Open($settings, 'OpenOrCreate', 'ReadWrite', 'None')
try {
    $app = Start-Process "$folder/Distrodeck.exe" -PassThru
    [void]$app.Handle # keeps the exit code available
    Wait-AnyWindow $app
    if ($app.HasExited) { throw 'The app closed without showing the failure' }
    if ($app.MainWindowTitle -in '', 'Distrodeck') { throw "The failure was not shown. Title found: '$($app.MainWindowTitle)'" }
    [void]$app.CloseMainWindow()
    if (-not $app.WaitForExit(10000) -or $app.ExitCode -ne 1) { throw 'The app did not end after the failure' }
}
finally { $lock.Dispose() }

# Closing the window leaves the app in the tray. The uninstaller must end it, and not stop because of it.
$app = Start-Process "$folder/Distrodeck.exe" -PassThru
Wait-AnyWindow $app
Start-Sleep 5
Assert-Window $app
[void]$app.CloseMainWindow()
if ($app.WaitForExit(3000)) { throw 'The app ended with its window, so it was not in the tray' }
Invoke-Setup "$folder/unins000.exe"
Start-Sleep 3
if (-not $app.HasExited) { throw 'The app is still open after uninstalling' }
if (Test-Path "$folder/Distrodeck.exe") { throw 'The app is still there after uninstalling' }
"Distrodeck $installed installed, opened and was removed."
