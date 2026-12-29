#!/bin/bash
# Builds the app and installs it on Windows, in %LOCALAPPDATA%\Programs\Distrodeck. It needs the .NET 10 Desktop Runtime there.
set -euo pipefail
cd "$(dirname "$0")/.."

system32=$(wslpath 'C:\Windows\System32')
local_app_data=$(wslpath "$($system32/cmd.exe /d /c 'echo %LOCALAPPDATA%' 2>/dev/null </dev/null | tr -d '\r\n')")
target="$local_app_data/Programs/Distrodeck"

rm -rf publish
dotnet publish src/Distrodeck.App -c Release -r win-x64 --no-self-contained -o publish -nologo -v q

if "$system32/taskkill.exe" /im Distrodeck.exe /f >/dev/null 2>&1 </dev/null; then sleep 1; fi
mkdir -p "$target"
rsync -r --delete publish/ "$target/"

"$system32/WindowsPowerShell/v1.0/powershell.exe" -NoProfile -Command '
  $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut("$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Distrodeck.lnk")
  $shortcut.TargetPath = "$env:LOCALAPPDATA\Programs\Distrodeck\Distrodeck.exe"
  $shortcut.Save()' </dev/null
echo "Installed in $target"
