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
    publish -->|with STORE_CLIENT_ID| store[Send the package<br/>to the Microsoft Store]
    publish -->|with WINGET_TOKEN| winget[Open the pull request<br/>in winget-pkgs]
```

- Release notes come from `CHANGELOG.md`, in English.
- The line below the title of the version, in both changelogs, is what the Microsoft Store shows as new.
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

The release workflow sends each version to the [Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4) when the repository has the secret `STORE_CLIENT_ID`. The texts, the images and the price stay as they are there: only the package and what is new change. The certification of Microsoft comes next, and may take days.

- Without the secret, or in a pre-release, the jobs are skipped.
- A failure appears in the job. The release stays published and the workflow does not fail.
- The job deletes a draft that is open in Partner Center. Finish or discard yours before the tag.
- The versions and the hashes of winapp and msstore are fixed in the workflow.

### Turn it on

No password is kept: GitHub signs a token for the job, and Microsoft Entra accepts only the one of this repository, in the environment `microsoft-store`, which only a tag can use.

1. In [Partner Center](https://partner.microsoft.com/dashboard/account/v3/tenantmanagement), create or associate a Microsoft Entra tenant. It is free.
2. In [Microsoft Entra](https://entra.microsoft.com), signed in to that tenant, register an application. Copy the **Application (client) ID** and the **Directory (tenant) ID**.
3. In the application, open **Certificates & secrets > Federated credentials**, add one of the type **Other issuer** and fill in:

   | Field | Value |
   | --- | --- |
   | Issuer | `https://token.actions.githubusercontent.com` |
   | Subject identifier | `repo:marcelo-roman@195764956/distrodeck@1515758392:environment:microsoft-store` |
   | Audience | `api://AzureADTokenExchange` |

4. In Partner Center, under **User management > Microsoft Entra applications**, add the application with the **Developer** role, the smallest one that can send versions. The seller ID is in **Account settings > Legal info**.
5. Run `./scripts/setup-repository.sh`, which creates the environment, and save the three identifiers:

   ```bash
   gh secret set STORE_TENANT_ID
   gh secret set STORE_SELLER_ID
   gh secret set STORE_CLIENT_ID
   ```

### By hand

1. Choose a version higher than the last one in the Store.
2. Check that `Identity` and `PublisherDisplayName` in the manifest are the ones in **Product management > Product identity** of Partner Center.
3. Build it with the .NET SDK and [winapp](https://github.com/microsoft/winappcli):

   ```powershell
   winget install Microsoft.winappcli --source winget
   ./scripts/build-package.ps1 -Version 1.3.0
   ```

   It leaves `dist/Distrodeck-<version>-store.msixbundle`, for x64 and ARM64. To turn on the question about statistics, put the key in the environment variable `StatisticsKey` first.
4. Try it. With Developer Mode on, `Add-AppxPackage -Register publish/msix/x64/AppxManifest.xml` installs it from its folder. Close the installed Distrodeck first: only one opens at a time.
5. Send the `.msixbundle` in [Partner Center](https://aka.ms/submitwindowsapp). It is not signed, because the Store signs it.

After changing the logo, create the icons again with `winapp manifest update-assets docs/images/logo.svg --manifest installer/msix/AppxManifest.xml`, and delete the `app.ico` it adds.

## winget

Each version goes to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) in a pull request. [`scripts/winget-manifests.sh`](../scripts/winget-manifests.sh) writes the manifests, for x64 and ARM64, with the hashes of the `SHA256SUMS.txt` of the release. It refuses a pre-release.

The identifier of the package is defined in that script. It does not change after the first publication.

### First version

It is sent by hand:

1. Write the manifests. The script prints their folder:

   ```bash
   gh release download v1.2.0 --pattern SHA256SUMS.txt --dir dist --clobber
   ./scripts/winget-manifests.sh 1.2.0 dist/SHA256SUMS.txt dist
   ```

2. On Windows, check them and install from them. `wslpath -w <folder>` prints the path that Windows uses. The first command needs a terminal as administrator. Close Distrodeck before installing: the silent installer stops while it is open.

   ```powershell
   winget settings --enable LocalManifestFiles
   winget validate --manifest <folder>
   winget install --manifest <folder>
   ```

3. Send them. [wingetcreate](https://github.com/microsoft/winget-create) asks for a login on GitHub, creates the fork of `winget-pkgs` and opens the pull request:

   ```powershell
   winget install Microsoft.WingetCreate --source winget
   wingetcreate submit <folder>
   ```

4. In the pull request, fill in the checklist, accept the Contributor License Agreement if the bot asks, and follow the validation until it is merged.

### Next versions

The `winget` job of the release workflow sends them when the repository has the secret `WINGET_TOKEN`. Create it after the first pull request is merged:

1. In the account that has the fork, create a [personal access token (classic)](https://github.com/settings/tokens/new) with only the `public_repo` scope. A fine-grained token cannot open a pull request in `winget-pkgs`.
2. Save it with `gh secret set WINGET_TOKEN`.

`public_repo` allows writing to every public repository of the account, including this one if the account can write to it. An account used only for the fork limits it to the fork.

After the release is published, the job writes the manifests, checks that winget already has the package and opens the pull request from a new branch of the fork. It does not follow the pull request: the validation and the approval happen in `winget-pkgs`.

- Without the secret, or in a pre-release, the job is skipped.
- A failure, such as an expired token, appears in the job. The release stays published and the workflow does not fail.
- If the job says that the fork could not be synced, press **Sync fork** on the page of the fork in GitHub and run the job again. GitHub refuses the sync by a token without the `workflow` scope when `winget-pkgs` changed its workflows.
- To try again, check that no pull request is open for the version and run the job again. The steps of the first version also work.
- The version and the hash of wingetcreate are fixed in the workflow.

## Statistics

The variable `STATISTICS_KEY` of the repository has the key of the app in [Aptabase](https://aptabase.com). Without it, neither the installer nor the app asks, and nothing is sent. The key is not a secret: it is inside the app that everyone downloads. What may be sent is in [Privacy](privacy.md).

`scripts/downloads.sh` prints how many times each file was downloaded.

## Attestation

When the repository is public, each file also gets a [build attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations). Check it with:

```bash
gh attestation verify <file> --repo marcelo-roman/distrodeck
```
