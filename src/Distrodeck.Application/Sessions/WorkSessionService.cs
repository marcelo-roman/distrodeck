using System.Runtime.InteropServices;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Sessions;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Sessions;

public sealed class WorkSessionService(
    SessionRecords records, IContainerGateway containers, ISessionTerminal terminal, IDesktop desktop, DistributionService distributions, VmWatcher watcher, AuditTrail audit, TimeProvider clock)
{
    // A server never ends, so a command that is still running after this time counts as started.
    public static readonly TimeSpan CommandTrial = TimeSpan.FromSeconds(3);

    // One session at a time: two that share a container must not both find it stopped.
    private readonly SemaphoreSlim _turn = new(1);

    // Nobody tells when a command ends in a terminal outside the app.
    public bool MayBeRunning(SessionCommand command) => command.TabId is null || IsRunning(command);

    public Task OpenAsync(SessionPlace place) => InTurnAsync(async () =>
    {
        if (records.FindOpen(place) is not null || records.Find(place) is not { } session) return;
        try
        {
            await audit.TrackAsync(AuditAction.SessionOpened, place.Name, () => StartAsync(place, session),
                Describe(place, session.Containers.Select(c => c.Name), session.Commands));
        }
        finally
        {
            watcher.Tick();
        }
    });

    public async Task<SessionClosing> CloseAsync(SessionPlace place)
    {
        var closing = SessionClosing.Nothing;
        await InTurnAsync(async () =>
        {
            if (records.FindOpen(place) is not { } open) return;
            var commands = open.Commands.Where(IsRunning).Select(c => c.Text).ToList();
            await audit.TrackAsync(AuditAction.SessionClosed, place.Name, async () => closing = await StopAsync(place, open),
                () => Describe(place, open.ListContainersToStop().Select(c => c.Container.Name).Except(closing.Containers.Select(c => c.Name)), commands));
        });
        return closing;
    }

    private async Task InTurnAsync(Func<Task> change)
    {
        await _turn.WaitAsync();
        try
        {
            await change();
        }
        finally
        {
            _turn.Release();
        }
    }

    private async Task StartAsync(SessionPlace place, WorkSession session)
    {
        try
        {
            await RunStepAsync(place, place.Distribution, () => StartDistributionAsync(place));
            foreach (var container in session.Containers) await RunStepAsync(place, container.Name, () => StartContainerAsync(place, container));
            foreach (var command in session.Commands) await RunStepAsync(place, command, () => StartCommandAsync(place, command));
            if (session.OpensEditor) await RunStepAsync(place, null, () => OpenEditorAsync(place));
            KeepStart(place, open => open with { IsComplete = true });
        }
        catch (SessionStepException) when (!HasSomethingToStop(place))
        {
            records.Forget(place);
            throw;
        }
    }

    private async Task RunStepAsync(SessionPlace place, string? name, Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (Exception e) when (IsExpected(e))
        {
            var open = Read(place);
            throw new SessionStepException(name, [.. open.Containers.Where(c => c.StartId is not null).Select(c => c.Container.Name), .. open.Commands.Where(IsRunning).Select(c => c.Text)], e);
        }
    }

    // The time that WSL takes to start must not count as time of the first command.
    private async Task StartDistributionAsync(SessionPlace place)
    {
        records.Keep(place, new(clock.GetUtcNow()));
        var all = await distributions.GetAllAsync(watcher.Current.IsRunning);
        if (all.FirstOrDefault(d => d.Name == place.Distribution) is { IsRunning: false } stopped) await distributions.StartAsync(stopped);
    }

    private async Task StartContainerAsync(SessionPlace place, ContainerReference container)
    {
        if (await FindStartAsync(place, container) is { } current)
        {
            KeepStart(place, open => open.With(new SessionContainer(container, current, ContainerOrigin.AlreadyOn)));
            return;
        }

        // Kept before it starts: if the app exits in the middle, the start goes on without it.
        var asked = new SessionContainer(container, null, ContainerOrigin.Started);
        KeepStart(place, open => open.With(asked));
        try
        {
            await containers.StartAsync(place.Distribution, container.Engine, container.Name);
        }
        catch (Exception e) when (IsExpected(e))
        {
            await CheckFailedStartAsync(place, asked);
            throw;
        }

        var started = asked with { StartId = await FindNewStartAsync(place, container) };
        KeepStart(place, open => open.With(started));
    }

    // A start that failed or took too long may have left the container on.
    private async Task CheckFailedStartAsync(SessionPlace place, SessionContainer asked)
    {
        try
        {
            var start = await FindStartAsync(place, asked.Container);
            KeepStart(place, open => start is null ? open.Without(asked) : open.With(asked with { StartId = start }));
        }
        catch (Exception e) when (IsExpected(e))
        {
            // The session keeps it as not known, and the failure to show is the one of the start.
        }
    }

    // The container did start, so not reading it is not a failed step.
    private async Task<string?> FindNewStartAsync(SessionPlace place, ContainerReference container)
    {
        try
        {
            return await FindStartAsync(place, container);
        }
        catch (Exception e) when (IsExpected(e))
        {
            return "";
        }
    }

    private Task<string?> FindStartAsync(SessionPlace place, ContainerReference container) => containers.FindStartAsync(place.Distribution, container.Engine, container.Name);

    private async Task StartCommandAsync(SessionPlace place, string text)
    {
        var line = ProjectCommands.InDirectory(place.Directory, text);
        if (terminal.IsRunning(place.Distribution, line)) return;
        var tab = await terminal.StartAsync(place.Distribution, $"{place.Name}: {text}", line);
        var command = new SessionCommand(text, tab?.Id);
        KeepStart(place, open => open.With(command));
        if (tab is null || await TryAsync(tab.ExitCode) is null or 0) return;
        Change(place, open => open.Without(command));
        throw new CommandFailedException(await tab.ExitCode);
    }

    private async Task<int?> TryAsync(Task<int> exitCode)
    {
        await Task.WhenAny(exitCode, Task.Delay(CommandTrial, clock));
        return exitCode.IsCompleted ? await exitCode : null;
    }

    private Task OpenEditorAsync(SessionPlace place)
    {
        desktop.OpenEditor(place.Distribution, place.Directory);
        return Task.CompletedTask;
    }

    // Saved once, at the end: if the app exits before it, the next Close finds stopped what this one stopped.
    private async Task<SessionClosing> StopAsync(SessionPlace place, OpenSession open)
    {
        List<(string Name, Exception Cause)> failures = [];
        var left = open;
        foreach (var command in open.Commands.Where(c => c.TabId is not null).Reverse())
        {
            await TryStopAsync(command.Text, failures, () =>
            {
                terminal.Stop(command.TabId!);
                left = left.Without(command);
                return Task.CompletedTask;
            });
        }

        List<LeftContainer> on = [];
        foreach (var container in open.ListContainersToStop().Reverse())
        {
            await TryStopAsync(container.Container.Name, failures, async () =>
            {
                if (await StopContainerAsync(place, container) is { } reason) on.Add(new(container.Container.Name, reason));
                else left = left.Without(container);
            });
        }

        if (failures.Count > 0)
        {
            records.Keep(place, left);
            throw new SessionNotClosedException([.. failures.Select(f => f.Name)], failures[0].Cause);
        }

        records.Forget(place);
        return new(on, [.. left.Commands.Select(c => c.Text)]);
    }

    // One failure does not keep the others on.
    private static async Task TryStopAsync(string name, List<(string Name, Exception Cause)> failures, Func<Task> stop)
    {
        try
        {
            await stop();
        }
        catch (Exception e) when (IsExpected(e))
        {
            failures.Add((name, e));
        }
    }

    // Null when it is off at the end.
    private async Task<LeftReason?> StopContainerAsync(SessionPlace place, SessionContainer container)
    {
        if (!await MayBeRunningAsync(place, container.Container)) return null;
        if (await FindStartAsync(place, container.Container) is not { } current) return null;
        if (string.IsNullOrEmpty(container.StartId) || current.Length == 0) return LeftReason.NotKnown;
        if (current != container.StartId) return LeftReason.StartedAgain;
        if (HandOver(place, container)) return LeftReason.UsedByAnotherSession;
        await containers.StopAsync(place.Distribution, container.Container.Engine, container.Container.Name);
        return null;
    }

    // Saved before this session is forgotten, so that there is always one that stops the container.
    // A distribution removed outside the app leaves sessions that nobody can close.
    private bool HandOver(SessionPlace place, SessionContainer container)
    {
        var registered = distributions.GetRegistered().Select(d => d.Name).ToHashSet();
        var (heir, session) = records.ListOpen().FirstOrDefault(o =>
            o.Place != place && registered.Contains(o.Place.Distribution) && o.Session.Uses(container, o.Place.Distribution == place.Distribution));
        if (heir is null) return false;
        records.Keep(heir, session.Receive(container));
        return true;
    }

    // Asking a distribution that is off would start it. Its own engine stopped with it, but the one that another distribution shares did not.
    private async Task<bool> MayBeRunningAsync(SessionPlace place, ContainerReference container)
    {
        if (container.Engine is ContainerEngine.Wsl) return watcher.Current.ContainerMemoryBytes > 0;
        var running = (await distributions.GetAllAsync(watcher.Current.IsRunning)).Where(d => d.IsRunning).ToList();
        if (running.Any(d => d.Name == place.Distribution)) return true;
        if (running.Any(d => d.Shares(container.Engine))) throw new DistributionStoppedException(place.Distribution);
        return false;
    }

    private bool HasSomethingToStop(SessionPlace place) => Read(place).ListContainersToStop().Count > 0 || Read(place).Commands.Any(MayBeRunning);

    private bool IsRunning(SessionCommand command) => command.TabId is { } tab && terminal.IsRunning(tab);

    private OpenSession Read(SessionPlace place) => records.Read(place) ?? new(clock.GetUtcNow());

    private void Change(SessionPlace place, Func<OpenSession, OpenSession> change) => records.Keep(place, change(Read(place)));

    private void KeepStart(SessionPlace place, Func<OpenSession, OpenSession> change) => Change(place, open => change(open) with { LastStartAt = clock.GetUtcNow() });

    private static bool IsExpected(Exception error) => error is WslException or ExternalException or IOException or UnauthorizedAccessException;

    private static string Describe(SessionPlace place, IEnumerable<string> names, IEnumerable<string> commands) =>
        $"{place.Distribution}: {string.Join(", ", names.Concat(commands).DefaultIfEmpty(place.Directory))}";
}
