# Code signing policy

**English** · [Português](code-signing.pt-BR.md)

**Current state:** the package of the [Microsoft Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4) is signed by Microsoft. The installers are not signed. The project applied to SignPath Foundation, which asked for one that is better known, and will apply again. The [release workflow](../.github/workflows/release.yml) signs the installers as soon as there is a certificate.

With a certificate, the installers have free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org). Windows shows *SignPath Foundation* as the publisher.

## What is signed

- `Distrodeck.exe` and the libraries of the project
- The installer and the uninstaller

Files made by others, such as the ones of .NET, keep the signature of their owners.

## How

Only a tag of this repository, built by its own workflow on GitHub, can be signed. No one signs a file made on their computer. A person approves each request after checking the tag and the result of the tests.

| Role | Who |
| --- | --- |
| Committers and reviewers | [Marcelo Roman](https://github.com/marcelo-roman) |
| Approvers | [Marcelo Roman](https://github.com/marcelo-roman) |

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. The exceptions are the checks for new versions and the usage statistics, which start only after a yes. See [Privacy](privacy.md).

## Check a file

In PowerShell, `Get-AuthenticodeSignature <file>` shows who signed it. Signed or not, every file of a release can be checked with its hash in `SHA256SUMS.txt`, and with:

```bash
gh attestation verify <file> --repo marcelo-roman/distrodeck
```

To report a problem with a signature, use the [security policy](../SECURITY.md).
