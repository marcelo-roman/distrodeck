using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Snapshots;
using Distrodeck.Domain.Snapshots;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Snapshots;

public sealed class SnapshotsViewModel : ListPageViewModel
{
    private static readonly TimeSpan MaximumAge = TimeSpan.FromMinutes(10);

    private readonly SnapshotService _snapshots;
    private readonly SnapshotRunner _runner;
    private readonly SnapshotSetup _setup;
    private readonly DistributionSession _session;
    private readonly IDesktop _desktop;
    private readonly IDialogService _dialogs;
    private readonly IClipboard _clipboard;
    private readonly Notifier _notifier;

    private IReadOnlyList<Snapshot>? _all;
    private readonly Freshness _freshness;
    private readonly IReadOnlyList<ActionViewModel> _configuredActions;
    private bool _isReading;

    private Snapshot? _snapshot;
    private string _folder = "";
    private IReadOnlyList<SnapshotEntry> _entries = [];

    public SnapshotsViewModel(
        SnapshotService snapshots, SnapshotRunner runner, SnapshotSetup setup, DistributionSession session,
        IDesktop desktop, IDialogService dialogs, IClipboard clipboard, Notifier notifier, TimeProvider clock)
    {
        (_snapshots, _runner, _setup, _session, _desktop, _dialogs, _clipboard, _notifier) = (snapshots, runner, setup, session, desktop, dialogs, clipboard, notifier);
        _freshness = new(clock);
        MainAction = Action(Strings.CopyNow, Glyphs.Save, new AsyncRelayCommand(CopyNowAsync));
        _configuredActions =
        [
            Action(Strings.CopyPassword, Glyphs.Key, new RelayCommand(CopyPassword)),
            Action(Strings.ConfigureWithEllipsis, Glyphs.Settings, new AsyncRelayCommand(ConfigureAsync)),
        ];
        runner.Progressed += (_, _) => Refresh();
        runner.Finished += (_, _) =>
        {
            _freshness.Expire();
            Refresh();
        };
    }

    public override string Title => Strings.Snapshots;
    public override string Glyph => Glyphs.Save;
    public override string SearchPrompt => Strings.SearchSnapshot;
    public override ActionViewModel? HeaderMainAction => _snapshots.IsConfigured ? base.HeaderMainAction : null;

    private string Distribution => _snapshots.Plan.Distribution;

    public override void Open()
    {
        Refresh();
        ReloadIfOld();
    }

    public override void OnSampled(bool isWindowActive)
    {
        if (isWindowActive) ReloadIfOld();
    }

    protected override bool HasData => _snapshots.IsConfigured && _all is not null;

    protected override EmptyState DescribeEmpty()
    {
        if (!_snapshots.IsConfigured)
            return new(Glyph, Strings.SnapshotsIntroduction, Strings.SnapshotsIntroductionText, Action(Strings.ConfigureSnapshots, Glyphs.Save, new AsyncRelayCommand(ConfigureAsync)));
        if (_all is not null) return new(Glyph, Strings.NoSnapshots, Strings.NoSnapshotsText, MainAction);
        if (_isReading) return EmptyState.Reading;
        return _session.IsRunning(Distribution)
            ? new(Glyphs.Warning, Strings.CouldNotRead, Strings.CouldNotReadText, Action(Strings.TryAgain, Glyphs.Refresh, new AsyncRelayCommand(ReloadAsync)))
            : new(Glyphs.Power, Strings.NeedsRunning.With(Distribution), Strings.NeedsRunningText, Action(Strings.Start, Glyphs.Play, new AsyncRelayCommand(ReloadAsync)))
            {
                Logo = DistributionLogos.Of(_session.Find(Distribution)),
            };
    }

    protected override string DescribePage()
    {
        if (_snapshot is not null) return Strings.SnapshotPlace.With(_snapshot.CreatedAt.ToString("g"), Shorten(_folder));
        var plan = _snapshots.Plan;
        if (!_snapshots.IsConfigured) return Strings.SnapshotsHint;
        var place = Strings.SnapshotsPlace.With(plan.Distribution, plan.Folder);
        return place + " " + DescribeSchedule(plan);
    }

    private static string DescribeSchedule(SnapshotPlan plan)
    {
        if (!plan.IsEnabled) return Strings.SnapshotsManual;
        return plan.LastRunAt is { } last ? Strings.SnapshotsLast.With(last) : Strings.SnapshotsSoon;
    }

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        HeaderActions = _snapshots.IsConfigured ? _configuredActions : [];
        var rows = _snapshot is { } current ? BuildEntries(current) : BuildSnapshots();
        return _runner.IsRunning ? rows.Prepend(BuildProgress()) : rows;
    }

    private IEnumerable<RowViewModel> BuildEntries(Snapshot snapshot) =>
        _entries.Where(e => Matches(e.Name)).Select(e => BuildEntry(snapshot, e)).Prepend(BuildBack());

    private IEnumerable<RowViewModel> BuildSnapshots()
    {
        if (!_snapshots.IsConfigured || _all is null) return [];
        return _all.Where(s => Matches(s.CreatedAt.ToString("g"), s.Distribution)).Select(BuildSnapshot);
    }

    private RowViewModel BuildBack()
    {
        var back = Action(Strings.Back, Glyphs.Back, new AsyncRelayCommand(GoBackAsync));
        return new() { Key = "..", Name = Strings.Back, Glyph = Glyphs.Back, Group = Shorten(_folder), PrimaryCommand = back.Command, Actions = [back] };
    }

    private string Shorten(string path) => _snapshot is { } s && path.StartsWith(s.Root, StringComparison.Ordinal) ? "~" + path[s.Root.Length..] : path;

    private RowViewModel BuildProgress() => new()
    {
        Key = "progress",
        Name = _runner.Progress is null ? Strings.SnapshotPreparing : Strings.SnapshotSending.With(_snapshots.Plan.Folder),
        Glyph = Glyphs.Progress,
        Group = Strings.InProgress,
        Description = _runner.Progress is { TotalBytes: > 0 } p ? Strings.SnapshotProgress.With(p.DoneBytes.ToSize(), p.TotalBytes.ToSize()) : null,
        Detail = _runner.Progress is { } progress ? progress.Fraction.ToString("P0") : null,
        Actions = [Action(Strings.Stop, Glyphs.Stop, new AsyncRelayCommand(_runner.StopAsync))],
    };

    private RowViewModel BuildSnapshot(Snapshot s)
    {
        var open = new AsyncRelayCommand(() => BrowseAsync(s, s.Root));
        return new()
        {
            Key = s.Id,
            Name = s.CreatedAt.ToString("g"),
            Glyph = Glyphs.Backup,
            Group = Strings.SavedCopies,
            Description = Strings.SnapshotSize.With(s.Distribution, s.Bytes.ToSize(), s.AddedBytes.ToSize()),
            PrimaryCommand = open,
            Actions = [Action(Strings.BrowseFiles, Glyphs.OpenFolder, open)],
            MoreActions = [Action(Strings.RestoreAll, Glyphs.Import, new AsyncRelayCommand(() => RestoreAsync(s, new(s.Root, true, s.Bytes))))],
        };
    }

    private RowViewModel BuildEntry(Snapshot s, SnapshotEntry e)
    {
        var open = new AsyncRelayCommand(() => BrowseAsync(s, e.Path));
        var restore = Action(Strings.RestoreWithEllipsis, Glyphs.Import, new AsyncRelayCommand(() => RestoreAsync(s, e)));
        return new()
        {
            Key = e.Path,
            Name = e.Name,
            Glyph = e.IsFolder ? Glyphs.Folder : Glyphs.Log,
            Group = Shorten(_folder),
            Detail = e.IsFolder ? null : e.Bytes.ToSize(),
            PrimaryCommand = e.IsFolder ? open : restore.Command,
            Actions = e.IsFolder ? [restore, Action(Strings.Open, Glyphs.OpenFolder, open)] : [restore],
        };
    }

    private async Task GoBackAsync()
    {
        if (_snapshot is not { } s) return;
        if (_folder != s.Root)
        {
            await BrowseAsync(s, _folder[.._folder.LastIndexOf('/')]);
            return;
        }

        CloseSnapshot();
        SearchText = "";
        Refresh();
    }

    private void CloseSnapshot() => (_snapshot, _folder, _entries) = (null, "", []);

    private async Task BrowseAsync(Snapshot snapshot, string folder)
    {
        if (!_session.Request(Distribution)) return;
        IReadOnlyList<SnapshotEntry>? entries = null;
        await _notifier.RunAsync(async () => entries = await _snapshots.GetEntriesAsync(snapshot, folder), Strings.Reading);
        if (entries is null) return;
        (_snapshot, _folder, _entries) = (snapshot, folder, entries);
        SearchText = "";
        Refresh();
    }

    private async Task RestoreAsync(Snapshot snapshot, SnapshotEntry entry)
    {
        var name = entry.Path == snapshot.Root ? Strings.AllFiles : entry.Name;
        if (AskRestorePlace(snapshot, name) is not { } toOriginalPlace || !_session.Request(Distribution)) return;
        var place = "";
        var succeeded = await _notifier.RunOperationAsync(async () => place = await _snapshots.RestoreAsync(snapshot, entry, toOriginalPlace), Strings.Restoring.With(name));
        if (!succeeded) return;
        _notifier.Show(Strings.RestoreDone.With(place));
        _desktop.OpenFolder(Distribution, entry.IsFolder ? place : place[..place.LastIndexOf('/')]);
    }

    private bool? AskRestorePlace(Snapshot snapshot, string name)
    {
        string[] places = [Strings.RestoreSeparate, Strings.RestoreOriginal];
        var result = _dialogs.ShowForm(new(Strings.RestoreTitle.With(name), Strings.Restore, [new(Strings.RestoreWhere, places[0], places)])
        {
            Message = Strings.RestoreMessage.With(snapshot.CreatedAt.ToString("g")),
        });
        return result is null ? null : result.Values[0] == Strings.RestoreOriginal;
    }

    private void ReloadIfOld()
    {
        if (_isReading || _snapshot is not null || !_freshness.IsOlderThan(MaximumAge)) return;
        if (!_snapshots.IsConfigured || !_session.IsRunning(Distribution)) return;
        _ = ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        _isReading = true;
        _freshness.Mark();
        Refresh();
        await _notifier.RunAsync(async () => _all = await _snapshots.GetAllAsync());
        _isReading = false;
        Refresh();
    }

    private async Task CopyNowAsync()
    {
        if (_runner.IsRunning) return;
        if (!_snapshots.IsConfigured)
        {
            await ConfigureAsync();
            return;
        }

        if (_session.Request(Distribution)) await _runner.RunAsync();
    }

    private void CopyPassword()
    {
        if (_snapshots.Password.Length == 0)
        {
            _notifier.Show(Strings.NoPassword, NotificationKind.Error);
            return;
        }

        _clipboard.CopyAndNotify(_snapshots.Password, _notifier);
    }

    private async Task ConfigureAsync()
    {
        if (_runner.IsRunning)
        {
            _notifier.Show(Strings.OperationInProgress, NotificationKind.Error);
            return;
        }

        if (!await _setup.RunAsync()) return;
        CloseSnapshot();
        _all = null;
        _freshness.Expire();
        Open();
        if (_snapshots.Plan.IsEnabled) await _runner.RunAsync();
    }
}
