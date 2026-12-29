# Privacy

**English** · [Português](privacy.pt-BR.md)

Distrodeck has no account and no ads. What it knows about your computer stays on your computer, in `%APPDATA%\Distrodeck`, or in `%USERPROFILE%\.distrodeck` if you installed it from the Microsoft Store. The package of the Store copies the data of the app from the installer the first time it opens. Uninstalling it leaves this folder, which has the password of your copies: delete it if you do not need it anymore.

## Usage statistics

They are **off until you say yes**. The installer asks, or the app asks once on the Home page, and everything works the same whatever you answer. Change your mind at any time in **Settings > History and data > Anonymous usage statistics**: turning it off also discards what was waiting to be sent.

They answer three questions: how many people open the app, which features are worth improving, and which errors happen out there.

### Everything that is sent

| Event | Details | Example |
| --- | --- | --- |
| `app_opened` | none | |
| `page_opened` | `page`: the page of the app | `Activity` |
| `action` | `action`: what you did, from a [fixed list](../src/Distrodeck.Domain/Audit/AuditEntry.cs); `outcome`: how it ended | `ContainerStopped`, `Succeeded` |
| `wsl_not_responding` | none | |
| `error` | `type`: the kind of the error, without its message | `IOException` |

Each event also has its time, the versions of Distrodeck and of Windows, the language of the app and a random number that lives in memory and changes every time the app opens.

### What is never sent

Names of distributions, projects, containers, users or computers; folders and files; commands and what they print; error messages; anything you type; an identifier of you or of your computer.

### Where it goes

To [Aptabase](https://aptabase.com), an open source service made for private statistics, on servers in the European Union. It works out the country and the region from the address of the connection and does not keep the address. To count how many people used the app in a day, it turns the address into a code with a secret that changes every day and is then deleted: after that, the code cannot be linked to you, nor to any other day. The events are kept for up to 5 years and, as nobody can tell whose they are, they cannot be deleted one by one. See its [privacy policy](https://aptabase.com/legal/privacy).

The code is in [StatisticsRecorder.cs](../src/Distrodeck.Application/Statistics/StatisticsRecorder.cs) and [AptabaseSender.cs](../src/Distrodeck.Infrastructure/Statistics/AptabaseSender.cs). A test fails if an event is missing from this page. The app that you build from the source code has no key, so it neither asks nor sends anything.

## Other connections

| To | When | Why |
| --- | --- | --- |
| GitHub | Once a day, unless you turn off the notice of new versions; and when you update. Never in the package of the Microsoft Store | To find and download new versions of Distrodeck |
| The sites of the tools | When you open Tools or Updates, and when you install one | To find and download their versions |
| GitHub | On the first file copy | To download [restic](https://restic.net), which makes the copies |
| The storage you choose | When a file copy runs | To store your copy, encrypted |

GitHub counts how many times each installer was downloaded. That number is public and has nothing about who downloaded it. The Microsoft Store gives the author its own numbers of installs and failures, under the [privacy statement of Microsoft](https://privacy.microsoft.com/privacystatement).

## Questions

[Open an issue](https://github.com/marcelo-roman/distrodeck/issues).
