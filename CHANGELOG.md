# Changelog

**English** · [Português](CHANGELOG.pt-BR.md)

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions: [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- You can install and update lazydocker from the Containers category in Tools.

## [1.3.1] - 2026-12-30

Each repository can have a work session, now also in the Microsoft Store.

### Changed

- From this version on, each release also goes to the Microsoft Store. The app is the same as 1.3.0.

## [1.3.0] - 2026-12-30

Each repository can have a work session.

### Added

- Work sessions: each repository can have the containers, commands and editor that it needs. Open starts them in this order, and Close stops only what the session started, also after the app restarts. A container that a session started and others use is stopped by the last one to close.

## [1.2.0] - 2026-12-29

The app is ready for the Microsoft Store.

### Added

- Package for the Microsoft Store, for x64 and ARM64. It is the same app, except that the Store updates it, it never asks for administrator rights, so it does not compact the virtual disk, and its data stays in `%USERPROFILE%\.distrodeck`. The first time it opens, it copies the data of the app from the installer, which does not change.

### Changed

- The terminal of the app looks like the Windows Terminal of each person: font, size, colors, cursor, margins and lines kept, read from the profile of the distribution. In Settings, the font size and the lines kept can still be different.

### Fixed

- Icons of prompts such as Oh My Zsh, Powerlevel10k and Starship show in the terminal of the app when the font of Windows Terminal has them. They were empty boxes. The separators and the lines show with any font.
- A language chosen in Settings that is not the one of Windows now applies to the whole window. Part of it stayed in the language of Windows.
- Uninstalling closes the app first. With the window closed and the app in the tray, the uninstaller stopped and removed nothing.

## [1.1.0] - 2026-12-29

The app no longer stops when WSL does, and the Usage page is new.

### Added

- Notice when WSL stops responding, in the window and in the tray, with buttons to try again and to restart it. The pages keep showing the last reading, and the app notices by itself when WSL is back.
- Usage: programs, projects and containers in tabs, with sorting, search and filters. Programs have their logo and a name people know, such as Jest, Vite or PostgreSQL, instead of `node` or `MainThread`.
- Usage: actions to end a program, open its folder or a terminal there, copy its command, read the logs of a container and stop it.
- Tables: drag a column to move it, or use its menu or Ctrl with the arrows. The order, the sorting and the number of rows are kept.
- Repositories: languages shown as icons, found from the files in Git.
- Anonymous usage statistics, off until you say yes. The installer shows the privacy policy and asks. See [everything that is sent](docs/privacy.md).

### Changed

- Usage reads everything in about 0.6 seconds. It took almost 3 on the same computer, with nine containers.
- Reading the repositories uses a fraction of the processor time it used before.
- Usage and Ports are read before you open them: one at a time, only with the window in use, and never while WSL is busy.
- WSL never gets more than three readings at a time, and equal ones are made only once.
- Usage: processes of the same program and project are one row. *Show each process* separates them.
- The list of distributions that can be installed is kept for one hour.

### Fixed

- A WSL that hangs no longer leaves pages loading forever or errors piling up.
- A reading that fails no longer empties the page.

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

[Unreleased]: https://github.com/marcelo-roman/distrodeck/compare/v1.3.1...HEAD
[1.3.1]: https://github.com/marcelo-roman/distrodeck/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/marcelo-roman/distrodeck/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/marcelo-roman/distrodeck/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/marcelo-roman/distrodeck/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/marcelo-roman/distrodeck/releases/tag/v1.0.0
