using System.Windows.Forms;
using Distrodeck.Application.Updates;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Backups;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Snapshots;

namespace Distrodeck.App.Services;

internal sealed class TrayIcon : IDisposable
{
    private const int NotificationMilliseconds = 10_000;

    private readonly NotifyIcon _icon = new();
    private readonly VmWatcher _watcher;
    private readonly WindowManager _windows;
    private readonly ShellViewModel _shell;
    private TrayState? _state;
    private Action? _openAnnouncement;

    public TrayIcon(VmWatcher watcher, WindowManager windows, ShellViewModel shell, TrayMenu menu, BackupScheduler backups, SnapshotRunner snapshots, UpdateChecker updates)
    {
        (_watcher, _windows, _shell) = (watcher, windows, shell);
        _icon.ContextMenuStrip = menu.Create();
        _icon.MouseClick += OnClick;
        _icon.BalloonTipClicked += (_, _) => OpenFromNotification();
        watcher.Sampled += (_, _) => ShowSample();
        watcher.IdleDetected += (_, _) => AnnounceIdle();
        watcher.BusyDetected += (_, _) => Announce(Strings.BusyTitle, Strings.BusyMessage.With(watcher.AveragePercent, VmWatcher.HistorySpan.TotalMinutes), () => Open(_shell.ActivityPage));
        backups.Announced += (_, text) => Announce(Strings.Backups, text);
        snapshots.Announced += (_, text) => Announce(Strings.Snapshots, text);
        updates.Found += (_, version) => Announce(Strings.NewVersionTitle, Strings.NewVersionAvailable.With(version), () => Open(_shell.UpdatesPage));
    }

    public void Show()
    {
        ShowSample();
        _icon.Visible = true;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }

    private void OnClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) _windows.Show();
    }

    private void OpenFromNotification()
    {
        if (_openAnnouncement is { } open) open();
        else _windows.Show();
    }

    private void Open(PageViewModel page)
    {
        _shell.CurrentPage = page;
        _windows.Show();
    }

    private void ShowSample()
    {
        var vm = _watcher.Current;
        _icon.Text = vm.IsRunning ? Strings.TrayOn.With(vm.MemoryBytes.ToGigabytes(), vm.Cores) : Strings.TrayOff;
        ShowState(TrayStates.Of(_watcher));
    }

    private void ShowState(TrayState state)
    {
        if (state == _state) return;
        _state = state;
        var previous = _icon.Icon;
        _icon.Icon = TrayIconFactory.Create(state);
        previous?.Dispose();
    }

    private void AnnounceIdle() =>
        Announce(Strings.ForgottenTitle, Strings.ForgottenMessage.With(_watcher.IdleFor!.Value.ToShortText(), _watcher.Current.MemoryBytes.ToGigabytes()));

    private void Announce(string title, string text, Action? open = null)
    {
        _openAnnouncement = open;
        _icon.ShowBalloonTip(NotificationMilliseconds, title, text, ToolTipIcon.Info);
    }
}
