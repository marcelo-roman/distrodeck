# Contributing

**English** · [Português](CONTRIBUTING.pt-BR.md)

Bug reports, translations, documentation and code are welcome, in English or Portuguese.

## Before you start

- **Bug:** open an issue with the bug form.
- **New feature:** open an issue before writing code, to agree on the idea.
- **Security problem:** do not open an issue. Follow [SECURITY.md](SECURITY.md).

## Set up

The app runs on Windows. Build and test it inside a WSL distribution or on any Linux. You need:

- The [.NET 10 SDK](https://dotnet.microsoft.com/download)
- `zsh`, for the alias tests. With `fish`, `ksh` and `mksh` installed, the tests run in them too
- `shellcheck`, to check the shell scripts
- To run it: Windows 11 with WSL 2, the .NET 10 Desktop Runtime on Windows, and `rsync` in the distribution

```bash
dotnet test                  # unit tests and shell scripts, in temporary home folders
dotnet format                # fixes formatting
./scripts/check-shell.sh     # checks the shell scripts
./scripts/install-dev.sh     # builds and installs on Windows, replacing the installed Distrodeck
```

## Send a change

1. Fork the repository and create a branch from `main`, such as `fix/export-path`.
2. Make one change per pull request. Add a test when behavior changes.
3. If users will notice the change, add a line under `Unreleased` in [CHANGELOG.md](CHANGELOG.md) and [CHANGELOG.pt-BR.md](CHANGELOG.pt-BR.md).
4. Open the pull request against `main`. The title follows [Conventional Commits](https://www.conventionalcommits.org/), such as `fix: keep the disk path on export`, and becomes the commit message.

CI must pass. A maintainer approves the run for first-time contributors.

## Code rules

- Dependencies point inwards. See [Architecture](docs/architecture.md).
- Files go in a folder by feature, never loose in the root of a project. In `src`, the namespace follows the folder.
- A port stays beside the use case that needs it, one interface per file.
- The time comes from the injected `TimeProvider`, never from `DateTime.Now`.
- Work that runs with the window closed implements `IBackgroundJob` and is registered with `AddBackgroundJob`.
- `ArchitectureTests` checks the layers, the folders and the clock.
- Methods are short and do one thing. Return early instead of nesting. No chained ternaries.
- Comments only explain a reason the code cannot show.
- Use a design pattern only when it removes duplication or separates responsibilities.
- The app never starts WSL or keeps it awake unless the user asked for it or scheduled it.
- Anything that deletes, overwrites or shuts down asks first and says what will be lost.
- Values go to shell scripts in base64, never as plain text in a command. Secrets go only through standard input.
- Interface texts live in `Strings.resx` (English) and `Strings.pt-BR.resx`. A test fails when a text is missing in one of them.
- Documents have an English version and a `.pt-BR.md` version. Change both.
- Texts are short and direct: say what happens, without adjectives.
- Code, comments and commits are in English.
- **Never test a destructive operation on a distribution you care about.** Import a disposable one.

## Add a language

1. Copy `src/Distrodeck.Presentation/Resources/Strings.resx` to `Strings.<language>.resx` and translate the values. Keep placeholders such as `{0}`.
2. In `src/Distrodeck.Infrastructure`, do the same with `Wsl/Scripts/messages.sh` (`messages.<language>.sh`) and `Settings/default-commands.json` (`default-commands.<language>.json`).
3. Add the language to `Languages` in `src/Distrodeck.Presentation/Settings/SettingsViewModel.cs`.
4. Add the language to `SatelliteResourceLanguages` in `src/Distrodeck.App/Distrodeck.App.csproj`.
5. Add the language to the tests in `tests/Distrodeck.Tests/Presentation/TextTests.cs` and `tests/Distrodeck.Tests/Infrastructure/LocalizationTests.cs`.

## License

Contributions are licensed under the [MIT License](LICENSE). Everyone taking part follows the [code of conduct](CODE_OF_CONDUCT.md).
