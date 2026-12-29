# Builds the installer and the portable zip into dist. Needs Windows, the .NET SDK and Inno Setup 6.
param([Parameter(Mandatory)][string]$Version, [ValidateSet('x64', 'arm64')][string]$Arch = 'x64')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location "$PSScriptRoot/.."

$publish = "publish/$Arch"
if (Test-Path $publish) { Remove-Item $publish -Recurse }
New-Item dist -ItemType Directory -Force | Out-Null
dotnet publish src/Distrodeck.App -c Release -r "win-$Arch" --self-contained -p:Version=$Version -p:DebugType=none -o $publish
$repository = dotnet msbuild src/Distrodeck.App -getProperty:RepositoryUrl
$publisher = dotnet msbuild src/Distrodeck.App -getProperty:Authors
Compress-Archive "$publish/*" "dist/Distrodeck-$Version-$Arch-portable.zip" -Force
& "${env:ProgramFiles(x86)}/Inno Setup 6/ISCC.exe" /Qp "/DAppVersion=$Version" "/DArch=$Arch" "/DPublisher=$publisher" "/DRepository=$repository" "/DSource=$((Resolve-Path $publish).Path)" "/O$((Resolve-Path dist).Path)" installer/distrodeck.iss
Get-ChildItem dist | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
