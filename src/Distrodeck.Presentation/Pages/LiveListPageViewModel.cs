using CommunityToolkit.Mvvm.Input;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Pages;

// Template for the lists read live from the selected distribution. Reading keeps WSL awake, so it only happens
// when the page opens, while the user is looking at it or when they ask.
public abstract class LiveListPageViewModel<T> : ListPageViewModel where T : class
{
    private T? _data;
    private string? _dataOf;
    private readonly Freshness _freshness;
    private bool _isReading;

    protected LiveListPageViewModel(DistributionSession session, Notifier notifier, TimeProvider clock)
    {
        (Session, Notifier, Clock) = (session, notifier, clock);
        _freshness = new(clock);
        HeaderActions = [Action(Strings.ReadAgain, Glyphs.Refresh, new AsyncRelayCommand(ReadAgainAsync))];
    }

    protected DistributionSession Session { get; }
    protected Notifier Notifier { get; }
    protected TimeProvider Clock { get; }

    protected T? Data => _dataOf == Session.SelectedName ? _data : null;

    protected virtual TimeSpan MaximumAge => TimeSpan.FromMinutes(5);
    protected virtual bool FollowsChanges => false;

    protected abstract Task<T> ReadAsync(string distribution);
    protected virtual EmptyState EmptyData => DescribeNothingFound();
    protected sealed override bool HasData => Data is not null;

    public override void Open()
    {
        Refresh();
        ReloadIfOld();
    }

    public override void OnSampled(bool isWindowActive)
    {
        if (isWindowActive && (FollowsChanges || _dataOf != Session.SelectedName)) ReloadIfOld();
    }

    protected sealed override EmptyState DescribeEmpty()
    {
        if (HasData) return EmptyData;
        if (_isReading) return EmptyState.Reading;
        if (Session.SelectedName is not { } name) return new(Glyphs.Distribution, Strings.NoDistributions) { Logo = Logo.Linux };
        return Session.IsRunning(name)
            ? new(Glyphs.Warning, Strings.CouldNotRead, Strings.CouldNotReadText, Read(Strings.TryAgain, Glyphs.Refresh))
            : new(Glyphs.Power, Strings.NeedsRunning.With(name), Strings.NeedsRunningText, Read(Strings.Start, Glyphs.Play)) { Logo = DistributionLogos.Of(Session.Selected) };

        ActionViewModel Read(string label, string glyph) => Action(label, glyph, new AsyncRelayCommand(() => ReloadAsync(name)));
    }

    protected async Task ReloadAsync(string distribution)
    {
        if (_isReading) return;
        _isReading = true;
        Refresh();
        T? data = null;
        await Notifier.RunAsync(async () => data = await ReadAsync(distribution));
        (_data, _dataOf, _isReading) = (data, distribution, false);
        _freshness.Mark();
        Refresh();
    }

    protected async Task ChangeAsync(Func<string, Task> change, string progress, string done)
    {
        if (Session.RequestSelected() is not { } distribution) return;
        if (await Notifier.RunAsync(() => change(distribution), progress, done)) await ReloadAsync(distribution);
    }

    private void ReloadIfOld()
    {
        if (Session.SelectedName is not { } name || !Session.IsRunning(name)) return;
        if (_dataOf != name || _freshness.IsOlderThan(MaximumAge)) _ = ReloadAsync(name);
    }

    private async Task ReadAgainAsync()
    {
        if (Session.RequestSelected() is { } distribution) await ReloadAsync(distribution);
    }
}
