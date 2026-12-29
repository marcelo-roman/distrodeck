# Releasing

**English** · [Português](releasing.pt-BR.md)

Versions follow [Semantic Versioning](https://semver.org/). The tag sets the version: no code changes are needed.

1. In a pull request, move the `Unreleased` items to a section with the new version and date, in [CHANGELOG.md](../CHANGELOG.md) and [CHANGELOG.pt-BR.md](../CHANGELOG.pt-BR.md).
2. After merging, tag `main` and push the tag:

   ```bash
   git switch main && git pull
   git tag -a v1.1.0 -m "Distrodeck 1.1.0"
   git push origin v1.1.0
   ```

The [release workflow](../.github/workflows/release.yml) does the rest:

```mermaid
flowchart LR
    tag[Tag v*] --> ci[Tests, style<br/>and Windows build]
    tag --> notes[Check release notes]
    ci --> installer[Build x64 and ARM64<br/>installers and .zip]
    notes --> installer
    installer --> test[Install, open and<br/>uninstall x64]
    test --> publish[Publish release<br/>and SHA256SUMS.txt]
```

- Release notes come from `CHANGELOG.md`, in English.
- A tag with a suffix, such as `v1.1.0-beta.1`, creates a pre-release. Without its own section, it uses the notes of the final version or `Unreleased`.
- Never move or reuse a tag. If a release is broken, publish a new version.

## Signing

The workflow signs the app, the uninstaller and the installer when the repository has a certificate in [SignPath](https://signpath.org). Without one, it builds them unsigned and SmartScreen may show a warning. See the [code signing policy](code-signing.md).

To turn it on:

1. [Apply](https://signpath.org/apply) to SignPath Foundation, which is free for open source. It asks for two-factor authentication in GitHub and in SignPath, and for some public reputation: a new project may be refused, and may apply again later. Its [terms](https://signpath.org/terms) are met by the code signing policy in the README, the link to it in each release and the privacy page of the installer. Keep them.
2. In SignPath, create the project `distrodeck`, the signing policy `release-signing` and the artifact configurations `app` and `setup`, from the files in [`installer/signpath`](../installer/signpath). Link the project to GitHub as a trusted build system.
3. In the repository, create the variable `SIGNPATH_ORGANIZATION_ID` and the secret `SIGNPATH_API_TOKEN`.
4. Update the text about signing in the README and in the policy.

SignPath refuses a file whose product name is not *Distrodeck* or whose product version is not the one of the release. Pre-releases are not signed.

A release then waits twice for an approval in SignPath: for the app and for the installer. The job fails if any file ends up without a valid signature. A new certificate still has to earn its reputation, so SmartScreen may warn about the first signed downloads.

## Microsoft Store

The package is built on Windows and sent by hand in [Partner Center](https://aka.ms/submitwindowsapp). The release workflow does not touch it.

1. Set the version in `Directory.Build.props` and, with a `.0` at the end, in [`installer/msix/AppxManifest.xml`](../installer/msix/AppxManifest.xml). A test fails when they differ. The Store only accepts a version higher than the last one, with zero in the fourth part.
2. Check that `Identity` and `PublisherDisplayName` in the manifest are the ones in **Product management > Product identity** of Partner Center.
3. Build it with the .NET SDK and [winapp](https://github.com/microsoft/winappcli):

   ```powershell
   winget install Microsoft.winappcli --source winget
   ./scripts/build-package.ps1
   ```

   It leaves `dist/Distrodeck-<version>-store.msixbundle`, for x64 and ARM64. To turn on the question about statistics, put the key in the environment variable `StatisticsKey` first.
4. Try it. With Developer Mode on, `Add-AppxPackage -Register publish/msix/x64/AppxManifest.xml` installs it from its folder. Close the installed Distrodeck first: only one opens at a time.
5. Send the `.msixbundle`. It is not signed, because the Store signs it.

After changing the logo, create the icons again with `winapp manifest update-assets docs/images/logo.svg --manifest installer/msix/AppxManifest.xml`, and delete the `app.ico` it adds.

## Statistics

The variable `STATISTICS_KEY` of the repository has the key of the app in [Aptabase](https://aptabase.com). Without it, neither the installer nor the app asks, and nothing is sent. The key is not a secret: it is inside the app that everyone downloads. What may be sent is in [Privacy](privacy.md).

`scripts/downloads.sh` prints how many times each file was downloaded.

## Attestation

When the repository is public, each file also gets a [build attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations). Check it with:

```bash
gh attestation verify <file> --repo marcelo-roman/distrodeck
```
