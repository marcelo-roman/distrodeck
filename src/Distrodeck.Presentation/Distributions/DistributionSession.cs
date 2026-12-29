using CommunityToolkit.Mvvm.ComponentModel;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Distributions;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Distributions;

public sealed partial class DistributionSession(
    DistributionService distributions, WorkspaceService workspaces, VmWatcher watcher, WslConnection connection, ISettingsStore settings, IDialogService dialogs, Notifier notifier)
    : ObservableObject
{
    private bool _isRefreshing;
    private bool _isReading;

    public event EventHandler? DistributionsChanged;

    public event EventHandler? WorkspaceChanged;

    [ObservableProperty]
    public partial IReadOnlyList<Distribution> All { get; private set; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Choices))]
    public partial IReadOnlyList<string> SelectableNames { get; private set; } = [];

    public IReadOnlyList<FormChoice> Choices => [.. SelectableNames.Select(n => new FormChoice(n, DistributionLogos.Of(Find(n))))];

    [ObservableProperty]
    public partial string? SelectedName { get; set; }

    public Distribution? Selected => Find(SelectedName);

    public bool IsResponding => connection.IsResponding;

    public WorkspaceSnapshot Workspace => SelectedName is { } name ? settings.Current.GetWorkspace(name) : new();

    public async Task RefreshAsync()
    {
        if (_isRefreshing) return;
        _isRefreshing = true;
        if (All.Count == 0) ShowRegistered();
        try
        {
            Update(await distributions.GetAllAsync(watcher.Current.IsRunning));
        }
        catch (WslException)
        {
            // The list comes from Windows, so it does not depend on WSL. The window shows when WSL does not respond.
            ShowRegistered();
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void ShowRegistered() => Update([.. distributions.GetRegistered().Select(d => d with { IsRunning = Find(d.Name)?.IsRunning ?? false })]);

    private void Update(IReadOnlyList<Distribution> current)
    {
        if (current.SequenceEqual(All)) return;
        All = current;
        UpdateSelection([.. current.Where(d => d.CanModify).Select(d => d.Name)]);
        DistributionsChanged?.Invoke(this, EventArgs.Empty);
        if (Workspace.Home.Length == 0) _ = RefreshWorkspaceAsync();
    }

    private void UpdateSelection(List<string> names)
    {
        if (!names.SequenceEqual(SelectableNames)) SelectableNames = names;
        if (SelectedName is not null && names.Contains(SelectedName)) return;
        SelectedName = names.Find(n => n == settings.Current.SelectedDistribution) ?? names.FirstOrDefault();
    }

    public Distribution? Find(string? name) => All.FirstOrDefault(d => d.Name == name);

    public bool IsRunning(string name) => watcher.Current.IsRunning && All.Any(d => d.Name == name && d.IsRunning);

    public bool CanRead(string name) => IsResponding && IsRunning(name);

    public string? RequestSelected() =>
        SelectedName is { } name && Request(name) ? name : null;

    public bool Request(string name) => IsRunning(name) || dialogs.Confirm(Strings.StartTitle.With(name), Strings.StartMessage, Strings.Start);

    public Task RefreshWorkspaceIfOldAsync() => workspaces.IsOld(Workspace) ? RefreshWorkspaceAsync() : Task.CompletedTask;

    public async Task RefreshWorkspaceAsync()
    {
        if (_isReading || SelectedName is not { } name || !CanRead(name)) return;
        _isReading = true;
        var isFirstReading = Workspace.ToolsReadAt is null;
        await notifier.ReadAsync(async () =>
        {
            await workspaces.RefreshAsync(name);
            WorkspaceChanged?.Invoke(this, EventArgs.Empty);
            if (isFirstReading) await workspaces.RefreshToolsAsync(name);
        }, isFirstReading ? Strings.ReadingDistribution.With(name) : null);
        _isReading = false;
        if (name != SelectedName) _ = RefreshWorkspaceIfOldAsync();
        WorkspaceChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RestartAsync(Distribution distribution)
    {
        var name = distribution.Name;
        if (!dialogs.Confirm(Strings.RestartTitle.With(name), Strings.StopMessage, Strings.Restart)) return;
        await notifier.RunAsync(() => distributions.RestartAsync(distribution), Strings.Restarting.With(name), Strings.RestartDone.With(name));
        await RefreshAsync();
    }

    public Task ShutdownWslAsync(bool isConfirmed = false) => TurnOffAsync(isConfirmed || dialogs.Confirm(Strings.ShutdownTitle, DescribeShutdown(), Strings.Shutdown),
        () => distributions.ShutdownAsync(isForced: !IsResponding), Strings.ShuttingDown, Strings.ShutdownDone);

    public Task RestartWslAsync()
    {
        if (SelectedName is not { } name) return Task.CompletedTask;
        var isForced = !IsResponding;
        return TurnOffAsync(
            dialogs.Confirm(Strings.RestartTitle.With("WSL"), isForced ? Strings.ForceRestartMessage : DescribeShutdown(), Strings.Restart),
            () => distributions.RestartWslAsync(name, isForced), Strings.Restarting.With("WSL"), Strings.RestartDone.With("WSL"));
    }

    private string DescribeShutdown()
    {
        var running = string.Join(", ", All.Where(d => d.IsRunning).Select(d => d.Name));
        return running.Length == 0 ? Strings.ShutdownMessage : $"{Strings.ShutdownMessage}\n{Strings.RunningNow.With(running)}";
    }

    private async Task TurnOffAsync(bool isConfirmed, Func<Task> action, string progress, string done)
    {
        if (!isConfirmed) return;
        if (notifier.IsBusy && IsResponding)
        {
            notifier.Show(Strings.OperationInProgress, NotificationKind.Error);
            return;
        }

        await notifier.RunAsync(action, progress, done);
        watcher.Tick();
        await RefreshAsync();
    }

    partial void OnSelectedNameChanged(string? value)
    {
        if (value is null || value == settings.Current.SelectedDistribution) return;
        settings.Current.SelectedDistribution = value;
        settings.Save();
        WorkspaceChanged?.Invoke(this, EventArgs.Empty);
        _ = RefreshWorkspaceIfOldAsync();
    }
}
