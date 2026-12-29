using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Activity;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Home;

public sealed partial class ContainerListViewModel(
    IContainerGateway containers, DistributionSession session, VmWatcher watcher, CommandRunner runner, AuditTrail audit, Notifier notifier, TimeProvider clock) : ObservableObject
{
    private static readonly TimeSpan MaximumAge = TimeSpan.FromSeconds(15);

    private readonly Freshness _freshness = new(clock);
    private Source? _readFrom;
    private bool _isReading;

    [ObservableProperty] public partial IReadOnlyList<RowViewModel> Rows { get; private set; } = [];
    [ObservableProperty] public partial EmptyState? EmptyState { get; private set; }

    private Source CurrentSource => new(
        session.SelectedName is { } name && session.IsRunning(name) ? name : null,
        HasWslContainers: watcher.Current.ContainerMemoryBytes > 0);

    public Task RefreshIfOldAsync() =>
        _readFrom == CurrentSource && !_freshness.IsOlderThan(MaximumAge) ? Task.CompletedTask : RefreshAsync();

    public async Task RefreshAsync()
    {
        var source = CurrentSource;
        if (source is { Distribution: null, HasWslContainers: false })
        {
            Show([], new(Glyphs.Container, Strings.ContainersWhenOn, Strings.ContainersWhenOnText));
            return;
        }

        if (_isReading) return;
        if (!session.IsResponding)
        {
            ShowSilence();
            return;
        }

        _isReading = true;
        await ReadAsync(source);
        (_isReading, _readFrom) = (false, source);
        _freshness.Mark();
    }

    private async Task ReadAsync(Source source)
    {
        EmptyState empty = new(Glyphs.Container, Strings.NoContainers);
        List<Container> found = [];
        if (source.Distribution is { } distribution && !await TryAddAsync(found, () => containers.GetContainersAsync(distribution)))
            empty = new(Glyphs.Container, Strings.DockerUnavailable.With(distribution), Strings.DockerUnavailableText);
        if (source.HasWslContainers) await TryAddAsync(found, containers.GetWslContainersAsync);
        if (session.IsResponding) Show([.. found.Select(c => BuildRow(source.Distribution ?? "", c))], empty);
        else ShowSilence();
    }

    // What was read before is still the best answer there is.
    private void ShowSilence()
    {
        if (Rows.Count == 0) Show([], new(Glyphs.Container, Strings.WslSilent, Strings.WslSilentEmpty));
    }

    private static async Task<bool> TryAddAsync(List<Container> found, Func<Task<IReadOnlyList<Container>>> read)
    {
        try
        {
            found.AddRange(await read());
            return true;
        }
        catch (WslException)
        {
            return false;
        }
    }

    private void Show(IReadOnlyList<RowViewModel> rows, EmptyState emptyState)
    {
        Rows = rows;
        EmptyState = rows.Count == 0 ? emptyState : null;
    }

    private RowViewModel BuildRow(string distribution, Container c) => new()
    {
        Key = $"{c.Engine}/{c.Name}",
        Name = c.Name,
        Glyph = Glyphs.Container,
        Logo = ProgramLogos.OfImage(c.Image),
        Description = $"{c.Image} · {c.Status}",
        Badge = c.Engine is ContainerEngine.Docker ? null : DescribeEngine(c.Engine),
        IsActive = c.IsRunning,
        Status = c.IsRunning ? Strings.Running : Strings.Stopped,
        Actions = [BuildLogsAction(c), c.IsRunning ? BuildStopAction(distribution, c) : BuildStartAction(distribution, c)],
    };

    private static string DescribeEngine(ContainerEngine engine) => engine is ContainerEngine.Wsl ? "WSL" : $"{engine}";

    private ActionViewModel BuildLogsAction(Container c) => new(Strings.ShowLogs, Glyphs.Log, new AsyncRelayCommand(() => runner.FollowLogsAsync(c.Engine, c.Name)));

    private ActionViewModel BuildStopAction(string distribution, Container c) => new(Strings.Stop, Glyphs.Stop,
        new AsyncRelayCommand(() => ChangeAsync(() => audit.TrackAsync(AuditAction.ContainerStopped, c.Name, () => containers.StopAsync(distribution, c.Engine, c.Name), distribution), Strings.Stopping.With(c.Name), Strings.StoppedDone.With(c.Name))));

    private ActionViewModel BuildStartAction(string distribution, Container c) => new(Strings.Start, Glyphs.Play,
        new AsyncRelayCommand(() => ChangeAsync(() => audit.TrackAsync(AuditAction.ContainerStarted, c.Name, () => containers.StartAsync(distribution, c.Engine, c.Name), distribution), Strings.Starting.With(c.Name), Strings.StartedDone.With(c.Name))));

    private async Task ChangeAsync(Func<Task> change, string progress, string done)
    {
        await notifier.RunAsync(change, progress, done);
        await RefreshAsync();
    }

    private sealed record Source(string? Distribution, bool HasWslContainers);
}
