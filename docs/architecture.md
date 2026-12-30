# Architecture

**English** · [Português](architecture.pt-BR.md)

Distrodeck is a single-process Windows app (.NET 10, WPF). It controls WSL through `wsl.exe` and runs shell scripts inside the distributions.

[Context](#context) · [Layers](#layers) · [Decisions](#decisions) · [Flows](#flows) · [Data](#data) · [Behavior](#behavior) · [Known limits](#known-limits)

## Context

```mermaid
flowchart LR
    user([User]) --> app

    subgraph windows [Windows]
        app[Distrodeck]
        registry[(Registry)]
        vm[vmmemWSL process]
        files[("%APPDATA%\Distrodeck<br/>.wslconfig")]
        tools[Editor, Explorer,<br/>diskpart, other terminals]
        terminal[Embedded terminal<br/>ConPTY + WebView2]
        wsl[wsl.exe]
        wslc[wslc.exe]
    end

    subgraph distro [Distribution]
        scripts[Shell scripts]
        docker[Docker or Podman]
        restic[restic]
    end

    store[("Folder in Windows")]

    app -->|lists distributions| registry
    app -->|measures memory and CPU| vm
    app -->|settings| files
    app -->|opens| tools
    app -->|commands| wsl
    app -->|containers of WSL| wslc
    app --> terminal
    terminal -->|commands and logs| wsl
    app -->|latest versions| sites[GitHub and sites<br/>of the tools]
    wsl -->|standard input| scripts
    wsl --> docker
    scripts --> docker
    scripts --> restic
    restic -->|encrypted copies| store
```

The registry and the `vmmemWSL` process can be read without starting WSL. Everything that goes through a distribution starts it.

## Layers

Ports and adapters, with dependencies pointing inwards. The project references enforce it: a wrong dependency does not compile.

```mermaid
flowchart TD
    App["<b>App</b><br/>WPF views, tray icon, composition root"]
    Presentation["<b>Presentation</b><br/>view models, texts, schedulers"]
    Infrastructure["<b>Infrastructure</b><br/>adapters: wsl.exe, registry, files, Docker"]
    Application["<b>Application</b><br/>use cases and ports"]
    Domain["<b>Domain</b><br/>entities and rules, no I/O"]

    App --> Presentation
    App --> Infrastructure
    Presentation --> Application
    Infrastructure -->|implements the ports| Application
    Application --> Domain
```

| Project | Contains | Must not contain |
| --- | --- | --- |
| `Distrodeck.Domain` | Entities, validation, health rules, idle detection | I/O |
| `Distrodeck.Application` | Use cases and the ports they need | Windows, `wsl.exe`, WPF |
| `Distrodeck.Infrastructure` | Implementations of the ports, scripts, output parsers | Rules, texts of the interface |
| `Distrodeck.Presentation` | View models, `Strings.resx`, confirmations, automatic backup and copy | WPF types |
| `Distrodeck.App` | Views, dialogs, tray icon, `App.xaml.cs` | Rules |

### Folders

Inside each project, files are grouped by feature, and the namespace follows the folder. Domain, Application and Presentation use the same feature names:

| Feature | Domain | Application | Presentation |
| --- | --- | --- | --- |
| `Activity` | Processes, what program each one is, ports | `IActivityGateway` | Activity and Ports pages |
| `Audit` | Entries, actions, results | `AuditTrail`, `WslObserver`, `IAuditStore` | Audit page, export to CSV |
| `Backups` | | `BackupService`, `IBackupFiles`, the plan | Backups page, `BackupScheduler` |
| `Commands` | Saved commands | `CommandService`, `ICommandLauncher` | Commands page, `CommandRunner` |
| `Distributions` | Distributions and their names | `DistributionService`, `TemplateService`, their ports | Distributions page, `DistributionSession`, `DistributionStarter` |
| `Maintenance` | Cleanup and health rules | `IMaintenanceGateway`, `IVirtualDisk`, `IDiskSpace` | Cleanup and Health pages |
| `Sessions` | What a session of a repository has, what an open one started | `WorkSessionService`, `SessionRecords`, `ISessionTerminal` | Actions and form of the Repositories page, `SessionTerminal` |
| `Statistics` | | `StatisticsRecorder`, `IStatisticsSender` | The question on the Home page and the switch in Settings |
| `Snapshots` | File copies | `SnapshotService`, `ISnapshotGateway`, the plan | File copies page, `SnapshotRunner`, `SnapshotSetup` |
| `Terminals` | | `ITerminalHost`, `ITerminalLooks`, `TerminalTranscript` | Terminal panel and its sessions |
| `Tools` | Catalog, versions, what can be updated | `ToolService`, `IToolGateway`, `IVersionFeed` | Tools page, `ToolJobs`, `ToolInstaller` |
| `Updates` | | `UpdateChecker`, `WslUpdates`, `IReleaseFeed`, `IAppInstaller` | Updates page |
| `VirtualMachine` | Samples, limits, profiles, options, idle time | `VmWatcher`, `WslConnection`, `UsageRecorder`, `ProfileService`, background jobs | Profiles page, `ProfileSwitcher`, `VmOptionsEditor` |
| `Workspaces` | Repositories, containers, aliases, templates | `WorkspaceService`, its ports | Repositories and Aliases pages |

The other folders:

| Project | Folders |
| --- | --- |
| `Distrodeck.Application` | `Desktop` (ports to Windows programs), `Product` (name, version and edition of the app), `Settings`, `Errors` (expected failures) |
| `Distrodeck.Presentation` | `Pages` (base classes of pages and rows), `Tables` (columns, filters, pages of rows), `Shell` (window, search, list of pages, reading ahead), `Home`, `Settings`, `About`, `Dialogs`, `Notifications`, `Common`, `Resources` |
| `Distrodeck.Infrastructure` | By what the adapter talks to: `Wsl`, `Machine`, `Desktop`, `Settings`, `Statistics`, `Updates` |
| `Distrodeck.App` | `Views`, `Controls`, `Services`, `Terminal` (the page of the embedded terminal and its bridge) |

A port stays beside the use case that needs it, one interface per file. Only entry points stay in the root of a project: `DependencyInjection.cs` and `App.xaml`.

`ArchitectureTests` fails when a project references the wrong layer, a namespace differs from its folder, a file is loose in the root of a project, or code reads the system clock.

A view model calls a service when there is a rule to apply. When there is none, it calls the port directly, as `HomeViewModel` does with `IContainerGateway`.

## Decisions

| Decision | Why | Cost |
| --- | --- | --- |
| **Ports and adapters** | `wsl.exe`, the registry and the disk are slow, destructive or missing on Linux. With fakes in their place, the rules are tested on any Linux. | One interface per external resource. |
| **View models without WPF** (MVVM) | Pages are tested without opening a window. | Dialogs and clipboard need interfaces. |
| **Forms in place of the page** | A question never appears away from the window. `ShellViewModel` holds the form, and leaving the page cancels it. | `ShellWindow.ShowForm` waits in a nested message loop, as `ShowDialog` does. |
| **`wsl.exe` as the only way into WSL** | It is the public interface of WSL, and needs no agent installed in the distribution. | Its output is text and must be parsed. |
| **Embedded shell scripts, through standard input** | Nothing to install or update in the distribution. One call reads many facts. They run in `bash` and `sh`. Commands and aliases of the user go through the shell of the user, found by `detect-shell.sh`. | Shell code needs its own tests and `shellcheck`. The shell reads the whole script before running it, because programs such as `docker.exe` consume the same input. |
| **Values in base64** | Names and paths are never read as shell code. | Scripts must decode them. |
| **VM measured from the process list** | Entering WSL to measure it would keep it awake. | Uses `NtQuerySystemInformation`, with fixed structure offsets. |
| **Distribution measured from the inside** | All distributions share one virtual machine, so Windows cannot tell them apart. | Only while the start page is in use and the distribution is on, because it delays its shutdown. |
| **A distribution turns itself off** before it is deleted, or to change its default user | WSL locks every distribution while it waits up to ten seconds for one to stop. | The services do not stop one by one, so it is only for distributions without work to lose. The default user goes to `/etc/wsl.conf`. |
| **Last reading kept in `settings.json`** | Repositories, tools and aliases can be browsed while WSL is off. | Data may be out of date until the next reading. |
| **The app never waits for WSL** | WSL can hang as a whole. A reading without an answer makes `WslConnection` ask WSL something trivial. If that fails too, WSL is *silent*: no other command starts, pages keep their last reading and the window and the tray say so. It is asked again after 10, 20, 40 and then every 60 seconds. | The commands that bring WSL back, `--shutdown` and `--terminate`, need a path of their own (`RecoverAsync`). |
| **Few readings at a time** | `ReadingQueue` lets three into WSL and shares the answer of equal ones. A page is read again only after eight times what its reading took. | A page may wait for its turn. |
| **Pages read ahead** | `ReadAhead` reads Usage and Ports before they are opened: one at a time, with the window in use, the distribution on and WSL not busy. | Some readings are never seen. |
| **Containers measured by their cgroups** | The kernel already has the numbers. `docker stats` takes two seconds to give the same ones. | The engine is still asked when a container has no known cgroup. |
| **Statistics only after a yes** | Usage data helps to choose what to improve, and belongs to the user. `StatisticsRecorder` takes only names written in the source code. The installer asks and leaves the answer in a file, which the app moves to its settings. See [Privacy](privacy.md). | Numbers cover only who agreed. |
| **restic** for file copies | Encryption and deduplication are already solved there. Version and hash are fixed. | A download on first use. Updates need a new version of the app. |
| **JSON files instead of a database** | Little data and one process. Files are written to a temporary one and then renamed. | The whole file is rewritten on each save. The audit history is the exception: one line is added for each action. |
| **ConPTY with xterm.js** for the embedded terminal | ConPTY is the pseudo terminal of Windows. xterm.js understands colors, full-screen programs and links. | Needs WebView2, which comes with Windows 11. Without it, the panel says so and commands can run in another terminal. |
| **The look comes from Windows Terminal** | The person already chose a font with icons and colors there. `WindowsTerminalSettings` resolves the profile of the distribution in the same order: profile, defaults of the person, what programs such as WSL added, factory values. | Background images, transparency, text smoothing and custom shortcuts are not followed. |
| **Tools installed from their official sites** | Distributions often ship old versions or none. The hash published by the authors is checked, except for the AWS CLI, whose authors publish none. | One recipe for each tool in `install-tool.sh`. |
| **Audit in the services** | The service that does the work records it, so no page can forget. An action made of others is one entry. | Services receive `AuditTrail`. |
| **One timer, many jobs** | `VmWatcher` samples every 5 seconds. The connection with WSL, usage history, WSL observer, statistics, version check, start with Windows, backup and copy implement `IBackgroundJob`, and `BackgroundJobs` runs them after each sample. The tray listens to the same sample. | A job must be registered with `AddBackgroundJob`. |
| **Injected clock** | Every class reads the time from `TimeProvider`. Schedules and expirations are tested with a fake clock. | One more constructor parameter. |
| **One long operation at a time** | Export, move and compact compete for the same disk. `Notifier` blocks the second one. | No queue: the user tries again. |
| **A failure is never silent** | `SplashWindow` covers the start. Without the main window, `ErrorWindow` shows the failure, with details to copy. A failed start then ends the app. | Failures need a second place to appear, besides `Notifier`. |
| **File copy outside that lock** | The first copy can take hours and must not block the rest. | `SnapshotRunner` has its own state and progress. |

### Patterns in the code

| Pattern | Where |
| --- | --- |
| Dependency injection | `AddApplication`, `AddInfrastructure` and `AddPresentation`, joined in `App.xaml.cs`. Services and pages are singletons. `AddBackgroundJob` registers a job. |
| Factory | `TrayIconFactory` |
| Facade | `SnapshotSetup`: folder, options and connection in one call |
| Strategy | `ICommandLauncher`: one for Linux, one for Linux as administrator, one for Windows |
| Repository | `ISettingsStore`, `IUsageStore`, `IAuditStore` |
| Observer | `IBackgroundJob`, run by `BackgroundJobs` after each sample. Events of `VmWatcher`, `WslConnection` and `DistributionSession` for the interface |
| Template method | `ListPageViewModel`, and `LiveListPageViewModel` for pages read live. |

## Flows

### Monitoring

Works with the window closed. It never enters WSL, except to ask whether it is back after it stopped responding.

```mermaid
sequenceDiagram
    participant Timer as Timer (5 s)
    participant Watcher as VmWatcher
    participant Monitor as IVmMonitor
    participant Jobs as Background jobs<br/>WslConnection, UsageRecorder, WslObserver,<br/>StatisticsRecorder, UpdateChecker, DistributionStarter,<br/>BackupScheduler, SnapshotRunner
    participant Tray as Tray icon

    Timer->>Watcher: Tick
    Watcher->>Monitor: Sample
    Monitor-->>Watcher: on or off, cores, memory
    Watcher->>Jobs: Sampled
    Watcher->>Tray: Sampled
    opt idle past the limit, or high CPU for 10 minutes
        Watcher->>Tray: IdleDetected or BusyDetected
    end
```

### Reading a distribution

Browsing never starts a distribution. Live pages read it only when it is running, or after the user agrees to start it.

```mermaid
flowchart TD
    open[Page opens] --> running{Distribution<br/>running?}
    running -->|yes| old{Reading is old?}
    old -->|yes| read[Send script to wsl.exe]
    old -->|no| show[Show current data]
    running -->|no| message[Ask for Refresh]
    message -->|Refresh| confirm{User agrees<br/>to start it?}
    confirm -->|yes| read
    confirm -->|no| message
    read --> parse[Parse the output] --> show
```

### Installing or updating a tool

`ToolJobs` runs one at a time, in a tab of the terminal, so the output can be read and a password can be typed.

```mermaid
sequenceDiagram
    participant Page as Tools or Updates page
    participant Jobs as ToolJobs
    participant Panel as Terminal panel
    participant Script as Scripts in the distribution
    participant Audit as AuditTrail

    Page->>Jobs: Add
    Jobs->>Panel: Run in a new tab
    Panel->>Script: Prepare as root: packages the tool needs
    Panel->>Script: Install as the user: download, check the hash, replace
    Script-->>Panel: Output and exit code
    Jobs->>Audit: Result
    Jobs->>Page: Read the tools again after the last one
```

### Backup of a distribution

The automatic backup runs only with WSL off.

```mermaid
sequenceDiagram
    participant Scheduler as BackupScheduler
    participant Backup as BackupService
    participant Distribution as DistributionService
    participant WSL as wsl.exe
    participant Files as IBackupFiles

    Scheduler->>Backup: Run (due and WSL off)
    Backup->>Distribution: Export
    Distribution->>WSL: --terminate
    Distribution->>WSL: --export to a partial file, then rename
    Backup->>Files: Read the whole .tar.gz, check CRC and length
    alt damaged
        Backup->>Files: Delete the new backup
    else valid
        Backup->>Files: Delete automatic backups beyond the limit
    end
```

### Copy of files

The automatic copy runs only while the distribution is on.

```mermaid
sequenceDiagram
    participant Runner as SnapshotRunner
    participant Service as SnapshotService
    participant Script as Scripts in the distribution
    participant Store as Destination

    Runner->>Service: Create (due and distribution on)
    Service->>Script: Password and options through standard input
    Script->>Script: Dump the Docker databases
    Script->>Store: restic backup (only changes, encrypted)
    Script-->>Runner: Progress, line by line
    opt every 7 days
        Service->>Script: Maintain
        Script->>Store: Keep 7 daily, 4 weekly, 6 monthly
        Script->>Store: Check the copies, reading back 2% of the data
    end
```

## Data

| Where | What | Protection |
| --- | --- | --- |
| `%APPDATA%\Distrodeck\settings.json` | Preferences, order of the columns, saved commands, plans, last reading, sessions of the repositories and what the open ones started | Plain text |
| `%APPDATA%\Distrodeck\usage.json` | Hours of use, 90 days | Plain text |
| `%APPDATA%\Distrodeck\audit.jsonl` | Audit history, one line for each action, 90 days unless changed in Settings. Includes the text of the commands | Plain text |
| `%LOCALAPPDATA%\Distrodeck\WebView2` | Cache of the embedded terminal, deleted by the uninstaller | None |
| `%APPDATA%\Distrodeck\secrets.json` | Password of the copies | Encrypted by Windows for the user (DPAPI) |
| `~/.local/share/distrodeck` | restic and temporary database dumps | Dumps are readable only by the Linux user and deleted after the copy |
| `%USERPROFILE%\.wslconfig` | Limits of the profile in use, network, memory return, idle time | Previous version in `.wslconfig.previous` |

- Secrets go to the scripts through standard input, never in a command line.
- Without the password, the copies cannot be read. The app cannot recover it.
- Distributions of Docker Desktop, Rancher Desktop and Podman are listed but cannot be changed.
- Deleting, overwriting and shutting down ask for confirmation in the view models. Services do not ask.

## Package of the Microsoft Store

The same code runs from the installer and from an MSIX package. `PackageIdentity` is the only place that asks Windows which one it is. `AddInfrastructure` chooses the adapters from the answer, and the pages read it in `AppEdition`.

| | Installer | Package | Why |
| --- | --- | --- | --- |
| Data | `%APPDATA%\Distrodeck` | `%USERPROFILE%\.distrodeck` | Windows deletes what a package writes in `AppData` when it is uninstalled, and the password of the copies would go with it |
| Copies of distributions | `%LOCALAPPDATA%\wsl` | `%USERPROFILE%\wsl` | The same, and WSL cannot see the private `AppData` of a package |
| Cache of the terminal | `%LOCALAPPDATA%\Distrodeck` | `LocalCache` of the package | WebView2 ignores the private `AppData`. In this folder, the cache leaves with the package |
| Start with Windows | `Run` key of the registry | Startup task in the manifest, off by default | The registry of a package is private. What the user turns off in Task Manager can only be turned on in Windows, so the app offers to open its settings |
| New versions | Asks GitHub and downloads | Left to the Store | A rule of the Store |
| Compact the virtual disk | Yes, as administrator | Hidden | The Store refuses apps that ask for administrator rights in any function |
| Update WSL | A button | Only shown | `wsl --update` asks for administrator rights |

- The first time the package opens, `DataImport` copies the data of the installer, which keeps its own. After that, each one follows its own path.
- The two share the lock of a single instance: only one is open at a time.
- The programs that the app opens, such as an editor or a terminal, run outside the package and write where they always did.

## Behavior

- Moving, compacting, increasing the disk, or exporting to `.vhdx` shuts down all of WSL: its virtual machine keeps the disks open until it stops. Exporting to `.tar.gz` or `.tar` stops only that distribution.
- The disk limit only goes up: reducing it could cut files off.
- Deleting a distribution imported without copying also deletes its `.vhdx`. That is how WSL works, and the form warns about it.
- The projects folder cannot be the home folder or one above it, because the cleanup deletes `node_modules` in it.
- The automatic version check never downloads or installs anything. Updating the app from the Updates page downloads the installer, checks its hash and closes the app.
- A tool is only updated when the app can replace it, or through the program that installed it, such as `npm`, `nvm` or `rustup`. One that came from a package is updated with the packages.
- Closing a tab with a running installation asks first.
- The embedded terminal opens only `http` and `https` links.
- WSL turned on or off by another program appears in the audit as observed.
- Compacting uses `diskpart` and asks for administrator rights. The package of the Microsoft Store does not offer it.
- Running MySQL, MariaDB and PostgreSQL containers are copied as SQL dumps. Stopped containers are copied as one archive per volume. Other running containers with volumes are skipped, with a warning.
- Databases are restored as files, to be imported by hand.
- [`snapshot-excludes.txt`](../src/Distrodeck.Infrastructure/Wsl/Scripts/snapshot-excludes.txt) lists what is left out of the copies.
- Aliases are written to a file the shell loads: `~/.config/aliases.zsh`, `~/.bash_aliases`, `~/.config/fish/conf.d/aliases.fish`, or `~/.config/aliases.sh` for `sh`, `dash`, `ash`, `ksh` and `mksh`. The previous version stays beside it.
- An environment template holds aliases and `apt` packages. Applying it never changes an existing alias.
- A session starts its containers, then its commands, then the editor. A command counts as started when it ends without an error or is still running after 3 seconds. A step that fails stops the next ones.
- Closing a session stops only what it started. It leaves running a container that was started again after that, also by its own restart policy (`restart: always`), and one whose start the app could not read.
- A container that a session started and other open sessions use is stopped by the last one to close. A container that was on before the sessions is stopped by none.
- A session ends when WSL turns off. One that started containers of WSL, which run in another virtual machine, ends when they are off too.
- A session belongs to the folder of the repository. A renamed repository must be set up again.
- Closing a session never starts a distribution. The containers of a stopped distribution may still be running in Docker Desktop, Rancher Desktop or a machine of Podman. While one of them is on, a session that started containers stays open until its distribution is on. For containers of Podman, only the machine of Podman counts.

## Known limits

- While WSL is silent, only `wsl --shutdown` or a restart of Windows may bring it back. The app offers the first, and forces it.
- A program is recognized by its command line. One that the app does not know appears with the name of its process.
- Usage history covers only the time the app was open.
- Checking a backup proves the file is complete. It does not prove the distribution starts from it.
- The automatic file copy covers one distribution.
- The automatic backup waits for WSL to be off. With distributions kept on, it only reminds the user.
- Containers of WSL need a version of WSL with `wslc.exe`.
- Closing a session does not stop commands that opened in a terminal outside the app, nor containers that a command created, such as `docker compose up -d`, unless they are chosen as containers of the session.
- When a container takes more than 1 minute to start, the step fails. If it comes on later, no session stops it.
- The sessions of a removed distribution cannot be closed. The containers that they had to stop in Docker Desktop, Rancher Desktop, a machine of Podman or WSL stay on.
- Aliases do not work in shells with another syntax, such as `tcsh`, `nu` and `rc`. Commands run in `bash` for them.
- The app updates itself only when it was installed by the installer. Otherwise the Updates page offers the download.
