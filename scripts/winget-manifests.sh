#!/bin/bash
# Writes the winget manifests of a released version, in the folders of microsoft/winget-pkgs, and prints the folder of the version.
#   winget-manifests.sh <version> <SHA256SUMS.txt of the release> <output folder>
set -euo pipefail
root=$(dirname "$0")/..
version=$1
sums=$2

# Never change the id after the first publication: winget uses it to recognize updates.
id=Romantech.Distrodeck
schema=1.28.0

fail() { echo "$1" >&2; exit 1; }

check_version() {
  [[ $version != *-* ]] || fail "$version is a pre-release, and winget only gets final versions"
  [[ $version =~ ^(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}$ ]] || fail "$version is not a version such as 1.2.0"
}

extract() { # file of the repository | pattern with a group
  local value
  value=$(sed -n "s|.*$2.*|\1|p" "$root/$1")
  [ -n "$value" ] || fail "$1 has nothing like $2"
  printf '%s\n' "$value"
}

hash_of() { # file of the release
  local hash
  hash=$(awk -v file="$1" '$2 == file { print $1 }' "$sums")
  [ -n "$hash" ] || fail "$sums has no $1"
  [[ $hash =~ ^[0-9a-f]{64}$ ]] || fail "$sums has a malformed hash for $1"
  echo "${hash^^}"
}

write() { # end of the file name | type of the manifest | fields
  cat > "$folder/$id$1.yaml" <<END
# yaml-language-server: \$schema=https://aka.ms/winget-manifest.$2.$schema.schema.json

PackageIdentifier: $id
PackageVersion: $version
$3
ManifestType: $2
ManifestVersion: $schema
END
}

check_version
publisher=$(extract Directory.Build.props '<Authors>\(.*\)</Authors>')
publisher_url=$(extract Directory.Build.props '<AuthorUrl>\(.*\)</AuthorUrl>')
repository=$(extract Directory.Build.props '<RepositoryUrl>\(.*\)</RepositoryUrl>')
app_id=$(extract installer/distrodeck.iss 'AppId={\({[^}]*}\)')
minimum_windows=$(extract installer/distrodeck.iss 'MinVersion=\([0-9.]*\)')
description=$(extract installer/msix/Strings/en/Resources.resw 'name="Description".*<value>\(.*\)</value>')
description_ptbr=$(extract installer/msix/Strings/pt-BR/Resources.resw 'name="Description".*<value>\(.*\)</value>')
files=$repository/blob/v$version

installers=
for arch in x64 arm64; do
  setup=Distrodeck-$version-$arch-setup.exe
  hash=$(hash_of "$setup")
  installers+="
- Architecture: $arch
  InstallerUrl: $repository/releases/download/v$version/$setup
  InstallerSha256: $hash"
done

letter=${id:0:1}
folder=$3/manifests/${letter,,}/${id//.//}/$version
mkdir -p "$folder"

write "" version "DefaultLocale: en-US"

# The silent installer returns 1 while the app is open.
write .installer installer "MinimumOSVersion: $minimum_windows.0
InstallerType: inno
Scope: user
InstallModes:
- interactive
- silent
- silentWithProgress
UpgradeBehavior: install
ExpectedReturnCodes:
- InstallerReturnCode: 1
  ReturnResponse: packageInUse
ProductCode: '${app_id}_is1'
Installers:$installers"

write .locale.en-US defaultLocale "PackageLocale: en-US
Publisher: $publisher
PublisherUrl: $publisher_url
PublisherSupportUrl: $repository/issues
PrivacyUrl: $files/docs/privacy.md
PackageName: Distrodeck
PackageUrl: $repository
License: MIT
LicenseUrl: $files/LICENSE
ShortDescription: $description
Moniker: distrodeck
Tags:
- backup
- docker
- linux
- wsl
- wsl2
ReleaseNotesUrl: $repository/releases/tag/v$version"

write .locale.pt-BR locale "PackageLocale: pt-BR
PrivacyUrl: $files/docs/privacy.pt-BR.md
ShortDescription: $description_ptbr"

echo "$folder"
