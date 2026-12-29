using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Statistics;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Activity;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Settings;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.Presentation.Shell;

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly VmWatcher _watcher;
    private readonly WslConnection _connection;
    private readonly ReadAhead _readAhead;
    private readonly StatisticsRecorder _statistics;
    private readonly ShellSearch _search;
    private readonly PageCatalog _pages;
    private bool _hasRestartFailed;

    public ShellViewModel(
        VmWatcher watcher, WslConnection connection, DistributionSession session, Notifier notifier, ShellSearch search, PageCatalog pages, TableMemory tables, ReadAhead readAhead, StatisticsRecorder statistics, TerminalPanelViewModel terminal)
    {
        (_watcher, _connection, _readAhead, _statistics, _search, _pages) = (watcher, connection, readAhead, statistics, search, pages);
        (Session, Notifier, Terminal) = (session, notifier, terminal);
        CurrentPage = pages.Home;
        tables.Follow(pages.All);
        session.WorkspaceChanged += (_, _) => CurrentPage.Open();
        session.DistributionsChanged += (_, _) => RefreshDistributionPages();
        connection.Changed += (_, _) => _ = OnConnectionChangedAsync();
    }

    public DistributionSession Session { get; }
    public Notifier Notifier { get; }
    public TerminalPanelViewModel Terminal { get; }
    public IReadOnlyList<PageViewModel> MainPages => _pages.Main;
    public IReadOnlyList<PageViewModel> FooterPages => _pages.Footer;
    public ActivityViewModel ActivityPage => _pages.Activity;
    public PageViewModel UpdatesPage => _pages.Updates;

    public bool IsPageVisible => Form is null;

    [ObservableProperty] public partial PageViewModel CurrentPage { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsPageVisible))] public partial FormViewModel? Form { get; private set; }
    [ObservableProperty] public partial bool IsOn { get; private set; }
    [ObservableProperty] public partial string Status { get; private set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsResponding))] public partial string? SilenceDetail { get; private set; }
    public bool IsResponding => SilenceDetail is null;
    [ObservableProperty] public partial bool IsSearchOpen { get; set; }
    [ObservableProperty] public partial string SearchText { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<RowViewModel> SearchResults { get; private set; } = [];
    [ObservableProperty] public partial RowViewModel? SelectedResult { get; set; }

    public async Task InitializeAsync()
    {
        ShowStatus();
        await Session.RefreshAsync();
        CurrentPage.Refresh();
        await Session.RefreshWorkspaceIfOldAsync();
    }

    public async Task OnSampledAsync(bool isWindowActive)
    {
        ShowStatus();
        CurrentPage.OnSampled(isWindowActive);
        if (isWindowActive || !_watcher.Current.IsRunning) await Session.RefreshAsync();
        if (isWindowActive) await _readAhead.RunAsync();
    }

    public void OpenPageAt(int index)
    {
        if (_pages.All.ElementAtOrDefault(index) is { } page) OpenPage(page);
    }

    public FormViewModel OpenForm(FormRequest request)
    {
        LeaveForm();
        IsSearchOpen = false;
        var form = new FormViewModel(request);
        form.Closed += (_, _) => Form = null;
        return Form = form;
    }

    public void LeaveForm() => Form?.Cancel();

    [RelayCommand]
    private Task CheckConnection() => _connection.CheckAsync();

    [RelayCommand]
    private async Task RestartWsl()
    {
        await Session.RestartWslAsync();
        _hasRestartFailed = !_connection.IsResponding;
        ShowStatus();
    }

    [RelayCommand]
    private void OpenSearch()
    {
        SearchText = "";
        ShowResults();
        IsSearchOpen = true;
    }

    [RelayCommand]
    private void CloseSearch() => IsSearchOpen = false;

    [RelayCommand]
    private void RunSearchResult(RowViewModel? result)
    {
        if ((result ?? SelectedResult)?.PrimaryCommand is not { } command) return;
        IsSearchOpen = false;
        LeaveForm();
        command.Execute(null);
    }

    private void OpenPage(PageViewModel page)
    {
        LeaveForm();
        CurrentPage = page;
    }

    private void RefreshDistributionPages()
    {
        if (CurrentPage == _pages.Home || CurrentPage == _pages.Distributions) CurrentPage.Refresh();
    }

    private void ShowStatus()
    {
        IsOn = _watcher.Current.IsRunning;
        SilenceDetail = DescribeSilence();
        Status = DescribeStatus();
    }

    private string DescribeStatus()
    {
        if (!IsResponding) return Strings.StatusSilent;
        return IsOn ? Strings.StatusOn.With(_watcher.Current.MemoryBytes.ToGigabytes()) : Strings.StatusOff;
    }

    private string? DescribeSilence()
    {
        if (_connection.SilentSince is not { } since) return null;
        return (_hasRestartFailed ? Strings.WslSilentAfterRestart : Strings.WslSilentDetail).With(since.LocalDateTime);
    }

    private async Task OnConnectionChangedAsync()
    {
        if (_connection.IsResponding) _hasRestartFailed = false;
        ShowStatus();
        CurrentPage.Refresh();
        if (!_connection.IsResponding) return;
        await Session.RefreshAsync();
        CurrentPage.Open();
    }

    private void ShowResults()
    {
        SearchResults = _search.Find(SearchText, OpenPage);
        SelectedResult = SearchResults.FirstOrDefault();
    }

    partial void OnCurrentPageChanged(PageViewModel value)
    {
        LeaveForm();
        _statistics.CountPage(value.GetType().Name.Replace("ViewModel", ""));
        value.Open();
    }

    partial void OnSearchTextChanged(string value) => ShowResults();
}
