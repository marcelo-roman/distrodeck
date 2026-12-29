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

The installers are not signed. SmartScreen may show a warning on first run.

When the repository is public, each file also gets a [build attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations). Check it with:

```bash
gh attestation verify <file> --repo marcelo-roman/distrodeck
```
