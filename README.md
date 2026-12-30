<img src="docs/images/logo.svg" alt="" width="96">

# Distrodeck

**English** · [Português](README.pt-BR.md)

Windows 11 app to monitor, back up and manage WSL distributions.

[![CI](https://github.com/marcelo-roman/distrodeck/actions/workflows/ci.yml/badge.svg)](https://github.com/marcelo-roman/distrodeck/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/marcelo-roman/distrodeck)](https://github.com/marcelo-roman/distrodeck/releases/latest)
[![Microsoft Store](https://img.shields.io/badge/Microsoft_Store-Distrodeck-blue)](https://apps.microsoft.com/detail/9N5KKPGDDBL4)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

## Features

- **Usage:** memory and CPU by program, project and container, with names and logos people know. End, stop, read the logs or open the folder from there. Idle hours in the last 7 days.
- **File copies:** encrypted and incremental, to a folder, such as one on another disk. Restore a file, a folder or everything.
- **Backups:** one or more whole distributions, on a schedule. Each backup is read back before old ones are deleted.
- **Cleanup:** caches, `node_modules` of idle projects, `Zone.Identifier` files and the virtual disk.
- **Containers:** start, stop and read the logs of those of Docker, Podman and WSL.
- **Profiles:** switch the memory and processor limits of WSL, its network and when it returns memory.
- **Health:** checks DNS, clock, interop, Docker, file watchers and disk space. Fixes clock, interop, Docker and file watchers.
- **Distributions:** create, clone, open, restart, stop, export, import, move, increase the disk and delete. Each one can have a note and start with Windows. Those of Docker Desktop, Rancher Desktop and Podman are protected.
- **Repositories:** branch, languages and last use of each Git repository. Opens it in the editor, terminal or browser. A session starts its containers, commands and editor together, and stops what it started.
- **Tools:** installs, updates and removes Docker, kubectl, Node.js, Go, .NET, Terraform and others. Works with `apt`, `dnf`, `pacman`, `zypper` and `apk`.
- **Updates:** new versions of the app, of WSL, of the tools and of the packages of the distribution, in one page.
- **Terminal:** built into the window, with the font and the colors of your Windows Terminal, tabs, search and the logs of containers and of the system. Ctrl+J opens it.
- **Audit:** what was done, when, by whom and with what result. Filters and export to CSV.
- **Resilience:** when WSL hangs, the app does not. It says so, keeps showing the last reading and can restart WSL.
- **Shortcuts:** ports, saved commands and aliases. Ctrl+K searches commands, repositories and pages.

The interface is in English or Brazilian Portuguese. It follows the language and the theme of Windows, or the ones chosen in Settings.

Commands and aliases use the shell of the user: `bash`, `zsh`, `sh`, `dash`, `ash`, `ksh`, `mksh` or `fish`. In other shells, commands run in `bash` and aliases are not available.

## When it starts WSL

- **Monitoring:** never.
- **Pages and actions:** asks before starting a stopped distribution. Usage and Ports are read ahead only if it is already on and the window is in use.
- **Start with Windows:** starts the distributions you choose, once, when the app opens.
- **Automatic backup:** starts WSL when the backup is due and WSL is off.
- **Automatic file copy:** runs only while the distribution is on.

## Install

Requires Windows 11 and WSL 2. Commands run in the terminal of the app, or in the one you choose: Windows Terminal, WezTerm, Alacritty or Windows Console.

**[Microsoft Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4)**, or `winget install 9N5KKPGDDBL4 --source msstore`. Signed by Microsoft and updated by the Store. It [differs in a few points](docs/architecture.md#package-of-the-microsoft-store) from the app of the installer.

**Installer:** download it from the [latest release](https://github.com/marcelo-roman/distrodeck/releases/latest): `x64` for most computers, `arm64` for Windows on ARM.
It needs no administrator rights.

The installers are not signed: Windows may show a SmartScreen warning. Hashes are in `SHA256SUMS.txt`.

Optional:

- [VS Code](https://code.visualstudio.com/), VS Code Insiders, Cursor, Windsurf, VSCodium or Zed, to open repositories
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows), for Windows commands. Without it, they run in Windows PowerShell.

## Code signing policy

The package of the [Microsoft Store](https://apps.microsoft.com/detail/9N5KKPGDDBL4) is signed by Microsoft. The installers are not signed: [SignPath Foundation](https://signpath.org), which signs open source for free, asks for a project that is better known. The project will apply again.

What is signed, how, and who approves it: [code signing policy](docs/code-signing.md).

## Privacy

- No account. Anonymous usage statistics only if you say yes, and you can see [everything that is sent](docs/privacy.md).
- Settings and history stay in `%APPDATA%\Distrodeck`, or in `%USERPROFILE%\.distrodeck` in the package of the Microsoft Store. Passwords are encrypted by Windows for your user.
- File copies go only to the destination you choose.
- Once a day, the app asks GitHub for the number of the latest version. It sends nothing about you, and can be turned off in Settings. The package of the Microsoft Store does not ask: the Store updates it.
- The Tools and Updates pages ask GitHub and the sites of the tools for their latest versions. Nothing is installed without a click.
- The audit history stays on your computer, for the number of days chosen in Settings. It includes the text of the commands that you run from the app.
- On first use, file copies download a fixed version of [restic](https://restic.net) and check its hash.

## Documentation

- [Architecture](docs/architecture.md): layers, decisions, flows and limits
- [Contributing](CONTRIBUTING.md): build, test and send a change
- [Releasing](docs/releasing.md)
- [Security](SECURITY.md)
- [Changelog](CHANGELOG.md)

## License

[MIT](LICENSE). The licenses of the [included components](installer/third-party.txt) are in the `licenses` folder of the app.

Made by [Marcelo Roman](https://marceloroman.com.br). Independent project, not affiliated with Microsoft, Docker or the Linux Foundation.
