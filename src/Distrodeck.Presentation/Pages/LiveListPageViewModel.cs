using CommunityToolkit.Mvvm.Input;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Pages;

// Template for the lists read live from the selected distribution. The last reading of each distribution stays on the page while a new
// one runs, or when WSL does not respond. Reading keeps WSL awake, so it only happens while the user has the window in use.
public abstract class LiveListPageViewModel<T> : ListPageViewModel, IReadAhead where T : class
{
    private const int ReadAheadTimesDuration = 60, ReloadTimesDuration = 8; // a slow reading is repeated less often
    private static readonly TimeSpan ReadAheadInterval = TimeSpan.FromMinutes(5); // longer than WSL waits to turn itself off

    private readonly Dictionary<string, LiveReading<T>> _readings = [];
    private readonly Dictionary<string, DateTimeOffset> _attempts = [];
    private bool _isReading;

    protected LiveListPageViewModel(DistributionSession session, Notifier notifier, TimeProvider clock)
    {
        (Session, Notifier, Clock) = (session, notifier, clock);
        HeaderActions = [Action(Strings.ReadAgain, Glyphs.Refresh, new AsyncRelayCommand(ReadAgainAsync))];
    }

    protected DistributionSession Session { get; }
    protected Notifier Notifier { get; }
    protected TimeProvider Clock { get; }

    // What changes all the time says nothing about a distribution that stopped.
    protected T? Data => FollowsChanges && Session is { IsResponding: true, SelectedName: { } name } && !Session.IsRunning(name) ? null : Reading?.Data;

    protected virtual TimeSpan MaximumAge => TimeSpan.FromMinutes(5);
    protected virtual bool FollowsChanges => false;
    protected virtual bool ReadsAhead => false;

    protected abstract Task<T> ReadAsync(string distribution);
    protected virtual string DescribeData(T data) => "";
    protected virtual EmptyState EmptyData => DescribeNothingFound();
    protected sealed override bool HasData => Data is not null;

    public bool IsDue => ReadsAhead && Session.SelectedName is { } name && IsOlderThan(name, LongerOf(ReadAheadInterval, Reading?.Duration * ReadAheadTimesDuration));

    private LiveReading<T>? Reading => Session.SelectedName is { } name ? _readings.GetValueOrDefault(name) : null;

    public Task ReadAheadAsync() => Session.SelectedName is { } name && Session.CanRead(name) ? ReloadAsync(name, isAutomatic: true) : Task.CompletedTask;

    public override void Open()
    {
        Refresh();
        ReloadIfOld();
    }

    public override void OnSampled(bool isWindowActive)
    {
        if (isWindowActive && (FollowsChanges || Data is null)) ReloadIfOld();
    }

    protected sealed override string DescribePage()
    {
        if (Data is null || Reading is not { } reading) return "";
        var readAt = Strings.ReadAt.With(reading.At.ToOffset(Clock.GetLocalNow().Offset));
        return DescribeData(reading.Data) is { Length: > 0 } text ? $"{text} · {readAt}" : readAt;
    }

    protected sealed override EmptyState DescribeEmpty()
    {
        if (HasData) return EmptyData;
        if (Session.SelectedName is not { } name) return new(Glyphs.Distribution, Strings.NoDistributions) { Logo = Logo.Linux };
        if (!Session.IsResponding) return new(Glyphs.Warning, Strings.WslSilent, Strings.WslSilentEmpty);
        if (_isReading) return EmptyState.Reading;
        return Session.IsRunning(name)
            ? new(Glyphs.Warning, Strings.CouldNotRead, Strings.CouldNotReadText, Read(Strings.TryAgain, Glyphs.Refresh))
            : new(Glyphs.Power, Strings.NeedsRunning.With(name), Strings.NeedsRunningText, Read(Strings.Start, Glyphs.Play)) { Logo = DistributionLogos.Of(Session.Selected) };

        ActionViewModel Read(string label, string glyph) => Action(label, glyph, new AsyncRelayCommand(() => ReloadAsync(name)));
    }

    protected async Task ReloadAsync(string distribution, bool isAutomatic = false)
    {
        if (_isReading) return;
        _isReading = true;
        if (Data is null) Refresh();
        await (isAutomatic ? Notifier.ReadAsync(ReadAndKeepAsync) : Notifier.RunAsync(ReadAndKeepAsync));
        _isReading = false;
        _attempts[distribution] = Clock.GetUtcNow();
        Refresh();
        if (Session.SelectedName != distribution && Data is null) ReloadIfOld();

        async Task ReadAndKeepAsync()
        {
            var startedAt = Clock.GetUtcNow();
            var data = await ReadAsync(distribution);
            var now = Clock.GetUtcNow();
            _readings[distribution] = new(data, now, now - startedAt);
        }
    }

    protected async Task ChangeAsync(Func<string, Task> change, string progress, string done)
    {
        if (Session.RequestSelected() is not { } distribution) return;
        if (await Notifier.RunAsync(() => change(distribution), progress, done)) await ReloadAsync(distribution);
    }

    private void ReloadIfOld()
    {
        if (Session.SelectedName is { } name && Session.CanRead(name) && IsOlderThan(name, LongerOf(MaximumAge, Reading?.Duration * ReloadTimesDuration))) _ = ReloadAsync(name, isAutomatic: true);
    }

    private bool IsOlderThan(string distribution, TimeSpan age) => !_attempts.TryGetValue(distribution, out var at) || Clock.GetUtcNow() - at >= age;

    private static TimeSpan LongerOf(TimeSpan first, TimeSpan? second) => second > first ? second.Value : first;

    private async Task ReadAgainAsync()
    {
        if (Session.RequestSelected() is { } distribution) await ReloadAsync(distribution);
    }
}
