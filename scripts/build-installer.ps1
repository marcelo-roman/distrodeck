# Builds the installer and the portable zip into dist. Needs Windows, the .NET SDK and Inno Setup 6.
#
# The certificate is not here: an outside service signs the files. So a signed build has steps, and the files are signed between them:
#   Publish   builds the app, and leaves in signing/<arch>/app what must be signed: the files of Distrodeck and the uninstaller
#   Package   takes the signed files back and builds the zip and the installer, which must be signed too
#   Verify    fails if anything is not signed
param(
    [Parameter(Mandatory)][string]$Version,
    [ValidateSet('x64', 'arm64')][string]$Arch = 'x64',
    [ValidateSet('All', 'Publish', 'Package', 'Verify')][string]$Step = 'All',
    [switch]$Signed
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location "$PSScriptRoot/.."

$publish = "publish/$Arch"
$uninstaller = "signing/$Arch/uninstaller"
$toSign = "signing/$Arch/app"
$policy = "publish/policy-$Arch"
$setup = "dist/Distrodeck-$Version-$Arch-setup.exe"
$zip = "dist/Distrodeck-$Version-$Arch-portable.zip"

function Reset-Folder([string]$Path) {
    if (Test-Path $Path) { Remove-Item $Path -Recurse }
    New-Item $Path -ItemType Directory -Force | Out-Null
}

function Get-OwnFiles([string]$Folder) { Get-ChildItem $Folder -Recurse -File | Where-Object { $_.Name -like 'Distrodeck*' -and $_.Extension -in '.exe', '.dll' } }

# The installer shows docs/privacy.md, so it needs the text without the marks of Markdown.
function Export-Policy {
    Reset-Folder $policy
    foreach ($language in @{ en = 'docs/privacy.md'; ptbr = 'docs/privacy.pt-BR.md' }.GetEnumerator()) {
        $text = (Get-Content $language.Value | Where-Object { $_ -notmatch '^\| ---|^\*\*English\*\*|^\[English\]' }) -join "`n"
        $text = $text -replace '\[([^\]]+)\]\((https:[^)]+)\)', '$1 ($2)' -replace '\[([^\]]+)\]\([^)]+\)', '$1'
        $text -replace '\*\*|`' -replace '(?m)^#+ ' -replace '(?m)^\| |( \|)+$' -replace ' \| ', ' - ' -replace "\n{3,}", "`n`n" |
            Set-Content "$policy/$($language.Key).txt" -Encoding utf8BOM
    }
}

function Invoke-Compiler {
    $project = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup
    $compiler = "${env:ProgramFiles(x86)}/Inno Setup 6/ISCC.exe", "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
    $options = "/DAppVersion=$Version", "/DArch=$Arch", "/DPublisher=$($project.Authors)", "/DRepository=$($project.RepositoryUrl)", "/DSource=$((Resolve-Path $publish).Path)", "/O$((Resolve-Path dist).Path)"
    if ($Signed) { $options += "/DSignedUninstallerDir=$((Resolve-Path $uninstaller).Path)" }
    if ($env:StatisticsKey) { Export-Policy; $options += "/DPrivacy=$((Resolve-Path $policy).Path)" }
    & $compiler /Qp @options installer/distrodeck.iss
}

# Inno Setup writes the uninstaller, stops, and only goes on when it finds the same file signed.
function Export-Uninstaller {
    Reset-Folder $uninstaller
    $PSNativeCommandUseErrorActionPreference = $false
    Invoke-Compiler
    $file = Get-ChildItem $uninstaller -Filter *.e32
    if (-not $file) { throw 'Inno Setup did not leave the uninstaller to be signed' }
    Copy-Item $file "$toSign/uninstaller.exe"
}

function Publish-App {
    Reset-Folder $publish
    dotnet publish src/Distrodeck.App -c Release -r "win-$Arch" --self-contained -p:Version=$Version -p:DebugType=none -o $publish
}

function Copy-FilesToSign {
    Reset-Folder $toSign
    $root = (Resolve-Path $publish).Path
    foreach ($file in Get-OwnFiles $publish) {
        $target = "$toSign/$([IO.Path]::GetRelativePath($root, $file.FullName))"
        New-Item (Split-Path $target) -ItemType Directory -Force | Out-Null
        Copy-Item $file $target
    }
}

function Restore-SignedFiles {
    $signedUninstaller = Get-ChildItem $uninstaller -Filter *.e32
    Copy-Item "$toSign/uninstaller.exe" $signedUninstaller
    Copy-Item "$toSign/*" $publish -Recurse -Force -Exclude uninstaller.exe
}

function Build-Package {
    Compress-Archive "$publish/*" $zip -Force
    Invoke-Compiler
    Get-ChildItem dist | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
}

function Assert-Signed {
    $files = @(Get-Item $setup, "$toSign/uninstaller.exe") + @(Get-OwnFiles $publish)
    foreach ($file in $files) {
        $signature = Get-AuthenticodeSignature $file
        if ($signature.Status -ne 'Valid') { throw "$($file.Name): $($signature.Status). $($signature.StatusMessage)" }
    }
    "$($files.Count) files signed by $((Get-AuthenticodeSignature $setup).SignerCertificate.Subject)"
}

New-Item dist -ItemType Directory -Force | Out-Null
if ($Step -in 'All', 'Publish') { Publish-App }
if ($Step -eq 'Publish' -and $Signed) { Copy-FilesToSign; Export-Uninstaller }
if ($Step -eq 'Package' -and $Signed) { Restore-SignedFiles }
if ($Step -in 'All', 'Package') { Build-Package }
if ($Step -eq 'Verify') { Assert-Signed }
