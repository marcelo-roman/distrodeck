# Changelog

**English** · [Português](CHANGELOG.pt-BR.md)

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions: [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.0.0] - 2026-12-28

First version.

### Added

- Distributions: create, clone, open, restart, stop, export, import, move, increase the disk and delete. Each one can have a note and start with Windows.
- Import of a `.vhdx` without copying it.
- Encrypted file copies to a folder, with restore of any file.
- Scheduled backups of one or more whole distributions, checked and rotated.
- Memory and CPU by project, container and program.
- Containers of Docker, Podman and WSL (`wslc`).
- Listening ports and the IP of the distribution, cleanup, health checks and usage profiles.
- Network, memory return and idle shutdown of WSL.
- Terminal inside the window, with tabs, search and the logs of containers and of the system. Windows Terminal, WezTerm, Alacritty or Windows Console can be used instead.
- Tools: installs, updates and removes Docker, kubectl, Node.js, Go, .NET, Terraform and others, with `apt`, `dnf`, `pacman`, `zypper` and `apk`.
- Updates of the app, of WSL, of the tools and of the packages of the distribution, in one page.
- Audit: what was done, when, by whom and with what result, with filters and export to CSV.
- Repositories with branch, language and last use, saved commands and aliases, in tables with filters and pages.
- Commands and aliases in `bash`, `zsh`, `sh`, `dash`, `ash`, `ksh`, `mksh` and `fish`.
- Choice of editor: VS Code, VS Code Insiders, Cursor, Windsurf, VSCodium or Zed.
- Choice of the projects folder of each distribution.
- Alert when there is a new version. It can be turned off in Settings.
- Interface in English and Brazilian Portuguese, in light and dark themes. It follows Windows, or the choice in Settings.
- Installers for x64 and ARM64, with .NET included.

[Unreleased]: https://github.com/marcelo-roman/distrodeck/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/marcelo-roman/distrodeck/releases/tag/v1.0.0
