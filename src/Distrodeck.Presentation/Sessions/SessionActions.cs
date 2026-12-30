using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Sessions;
using Distrodeck.Domain.Sessions;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Sessions;

public sealed class SessionActions(WorkSessionService sessions, SessionRecords records, SessionForm form, DistributionSession session, IDialogService dialogs, Notifier notifier)
{
    private readonly Dictionary<SessionPlace, string> _progress = [];

    public string? ProgressOf(SessionPlace place) => _progress.GetValueOrDefault(place);

    public IReadOnlyList<(SessionPlace Place, OpenSession Session)> ListOpen(string distribution) => [.. records.ListOpen().Where(o => o.Place.Distribution == distribution)];

    public string? Describe(SessionPlace place) => records.FindOpen(place) is { } open ? Describe(open) : null;

    public string Summarize(string distribution) => string.Join('\n', ListOpen(distribution).Select(o => $"{o.Place.Directory}: {Describe(o.Session)}"));

    public IReadOnlyList<ActionViewModel> BuildMain(SessionPlace place, Action refresh)
    {
        if (records.FindOpen(place) is not null) return [new(Strings.CloseSession, Glyphs.Stop, new AsyncRelayCommand(() => CloseAsync(place, refresh)))];
        return records.Find(place) is null ? [] : [new(Strings.OpenSession, Glyphs.Play, new AsyncRelayCommand(() => OpenAsync(place, refresh)))];
    }

    public IReadOnlyList<ActionViewModel> BuildMenu(SessionPlace place, Action refresh)
    {
        ActionViewModel configure = new(Strings.ConfigureSession, Glyphs.Settings, new AsyncRelayCommand(() => ConfigureAsync(place, refresh)));
        return records.Find(place) is null ? [configure] : [configure, new(Strings.RemoveSession, Glyphs.Delete, new RelayCommand(() => Remove(place, refresh)))];
    }

    private Task OpenAsync(SessionPlace place, Action refresh) =>
        session.Request(place.Distribution) ? ShowProgressAsync(place, Strings.OpeningSession, () => OpenAsync(place), refresh) : Task.CompletedTask;

    private async Task OpenAsync(SessionPlace place)
    {
        await notifier.RunAsync(() => sessions.OpenAsync(place), Strings.OpeningSessionOf.With(place.Name), Strings.SessionOpened.With(place.Name));
        await session.RefreshAsync();
    }

    private Task CloseAsync(SessionPlace place, Action refresh) => ShowProgressAsync(place, Strings.ClosingSession, () => CloseAsync(place), refresh);

    private async Task CloseAsync(SessionPlace place)
    {
        var closing = SessionClosing.Nothing;
        if (await notifier.RunAsync(async () => closing = await sessions.CloseAsync(place), Strings.ClosingSessionOf.With(place.Name))) notifier.Show(Describe(place, closing));
    }

    // Reading the row again while it changes keeps a second click from starting the same thing.
    private async Task ShowProgressAsync(SessionPlace place, string progress, Func<Task> change, Action refresh)
    {
        if (!_progress.TryAdd(place, progress)) return;
        refresh();
        try
        {
            await change();
        }
        finally
        {
            _progress.Remove(place);
            refresh();
        }
    }

    private async Task ConfigureAsync(SessionPlace place, Action refresh)
    {
        if (!session.Request(place.Distribution) || await form.AskAsync(place, records.Find(place)) is not { } chosen) return;
        records.Save(place, chosen);
        refresh();
    }

    private void Remove(SessionPlace place, Action refresh)
    {
        if (!dialogs.Confirm(Strings.RemoveSessionTitle.With(place.Name), Strings.RemoveSessionMessage, Strings.Remove)) return;
        records.Remove(place);
        refresh();
    }

    private string Describe(OpenSession open)
    {
        List<string> text = [open.IsComplete ? Strings.SessionIsOpen : Strings.SessionIsIncomplete];
        var seen = open.Containers.Where(c => c.StartId is not null).ToLookup(c => c.Origin, c => c.Container.Name);
        List<string> started = [.. seen[ContainerOrigin.Started], .. open.Commands.Where(sessions.MayBeRunning).Select(Describe)];
        if (started.Count > 0) text.Add(Strings.SessionStarted.With(string.Join(", ", started)));
        if (seen.Contains(ContainerOrigin.Received)) text.Add(Strings.SessionReceived.With(string.Join(", ", seen[ContainerOrigin.Received])));
        return string.Join(". ", text);
    }

    private static string Describe(SessionCommand command) => command.TabId is null ? Strings.InYourTerminal.With(command.Text) : command.Text;

    private static string Describe(SessionPlace place, SessionClosing closing)
    {
        List<string> text = [Strings.SessionClosed.With(place.Name)];
        text.AddRange(closing.Containers.GroupBy(c => c.Reason, c => c.Name).Select(g => FormatLeft(g.Key).With(string.Join(", ", g))));
        if (closing.Commands.Count > 0) text.Add(Strings.SessionKeptCommands.With(string.Join(", ", closing.Commands)));
        return string.Join(' ', text);
    }

    private static string FormatLeft(LeftReason reason) => reason switch
    {
        LeftReason.UsedByAnotherSession => Strings.SessionLeftInUse,
        LeftReason.StartedAgain => Strings.SessionLeftStartedAgain,
        _ => Strings.SessionLeftNotKnown,
    };
}
