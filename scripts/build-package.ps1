# Builds the package of the Microsoft Store for x64 and ARM64 into dist. Needs Windows, the .NET SDK and winapp (winget install Microsoft.winappcli --source winget).
#
# The Store signs the package, so it leaves here unsigned. Windows only installs an unsigned package from its folder, with Developer Mode on:
#   Add-AppxPackage -Register publish/msix/x64/AppxManifest.xml
param(
    [string]$Version, # the one of Directory.Build.props, when empty
    [ValidateSet('x64', 'arm64')][string[]]$Arch = @('x64', 'arm64')
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:WINAPP_CLI_TELEMETRY_OPTOUT = '1'
Set-Location "$PSScriptRoot/.."

if (!$Version) { $Version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version | Select-Object -First 1 }
$source = 'installer/msix'

function Reset-Folder([string]$Path) {
    if (Test-Path $Path) { Remove-Item $Path -Recurse -Force }
    New-Item $Path -ItemType Directory -Force | Out-Null
}

function Export-Manifest([string]$Architecture, [string]$Folder) {
    $manifest = [xml]::new()
    $manifest.PreserveWhitespace = $true
    $manifest.Load("$PWD/$source/AppxManifest.xml")
    $manifest.Package.Identity.Version = "$Version.0"
    $manifest.Package.Identity.ProcessorArchitecture = $Architecture
    $manifest.Save("$PWD/$Folder/AppxManifest.xml")
}

# The index of the texts and of the sizes of the icons. The strings themselves go inside it.
function Export-Resources([string]$Folder) {
    Copy-Item "$source/Assets" $Folder -Recurse
    Copy-Item "$source/Strings" $Folder -Recurse
    $settings = "$Folder/priconfig.xml"
    winapp tool --quiet makepri createconfig /cf $settings /dq en_pt-BR /pv 10.0.0 /o | Out-Null
    # Without this, makepri would split the index in files that only a bundle of resources reads.
    $config = [xml](Get-Content $settings)
    $packaging = $config.resources.SelectSingleNode('packaging')
    if ($packaging) { [void]$config.resources.RemoveChild($packaging); $config.Save("$PWD/$settings") }
    winapp tool --quiet makepri new /pr $Folder /cf $settings /mn "$Folder/AppxManifest.xml" /of "$Folder/resources.pri" /o | Out-Null
    Remove-Item $settings, "$Folder/Strings" -Recurse
}

New-Item dist -ItemType Directory -Force | Out-Null
$folders = @(foreach ($architecture in $Arch) {
    $folder = "publish/msix/$architecture"
    Reset-Folder $folder
    dotnet publish src/Distrodeck.App -c Release -r "win-$architecture" --self-contained -p:Version=$Version -p:DebugType=none -o $folder | Out-Host
    Export-Manifest $architecture $folder
    Export-Resources $folder
    $folder
})

$output = "dist/Distrodeck-$Version-store.$(if ($Arch.Count -gt 1) { 'msixbundle' } else { 'msix' })"
if (Test-Path $output) { Remove-Item $output }
winapp package @folders --no-sign --skip-pri --output $output
Get-Item $output | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
