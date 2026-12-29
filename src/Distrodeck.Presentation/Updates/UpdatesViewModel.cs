using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Product;
using Distrodeck.Application.Tools;
using Distrodeck.Application.Updates;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Tools;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;
using Distrodeck.Presentation.Tools;

namespace Distrodeck.Presentation.Updates;

public sealed class UpdatesViewModel : ListPageViewModel
{
    private const string AppKey = "app", WslKey = "wsl", AllPackages = "packages";
    private static readonly TimeSpan MaximumAge = TimeSpan.FromHours(6);
    private static readonly TimeSpan WslUpdateTime = TimeSpan.FromMinutes(10);

    private readonly UpdateChecker _checker;
    private readonly AppUpdate _app;
    private readonly WslUpdates _wsl;
    private readonly ToolService _tools;
    private readonly ToolInstaller _installer;
    private readonly ToolJobs _jobs;
    private readonly DistributionSession _session;
    private readonly IDialogService _dialogs;
    private readonly AuditTrail _audit;
    private readonly AppEdition _edition;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;
    private readonly Dictionary<string, (DateTimeOffset ReadAt, IReadOnlyList<PackageUpdate> Updates)> _packages = [];
    private DateTimeOffset? _checkedAt;
    private bool _isReading;

    public UpdatesViewModel(
        UpdateChecker checker, AppUpdate app, WslUpdates wsl, ToolService tools, ToolInstaller installer, ToolJobs jobs, DistributionSession session,
        IDialogService dialogs, AuditTrail audit, AppEdition edition, Notifier notifier, TimeProvider clock)
    {
        (_checker, _app, _wsl, _tools, _installer, _jobs, _session) = (checker, app, wsl, tools, installer, jobs, session);
        (_dialogs, _audit, _edition, _notifier, _clock) = (dialogs, audit, edition, notifier, clock);
        Table = new(Strings.Name, new TableColumn(Strings.CurrentVersion, 1, 130), new TableColumn(Strings.NewVersion, 1, 130), new TableColumn(Strings.Kind, 0.8, 110, Strings.Kind)) { ActionsWidth = 150 };
        HeaderActions = [Action(Strings.CheckNow, Glyphs.Refresh, new AsyncRelayCommand(CheckNowAsync))];
        MainAction = Action(Strings.UpdateAll, Glyphs.Update, new RelayCommand(UpdateAll));
        jobs.Changed += (_, _) => Refresh();
        jobs.Finished += (_, _) => _ = CheckAsync(_session.SelectedName);
        checker.Found += (_, _) => Refresh();
    }

    public override string Title => Strings.Updates;
    public override string Glyph => Glyphs.Sync;
    public override string SearchPrompt => Strings.SearchUpdate;

    private IReadOnlyList<PackageUpdate> Packages => _session.SelectedName is { } name && _packages.TryGetValue(name, out var read) ? read.Updates : [];
    private IEnumerable<ToolStatus> Tools => _session.SelectedName is { } name ? _tools.GetTools(name).Where(t => t.HasUpdate) : [];

    private bool IsMissingDistribution => _session.SelectedName is { } name && !_packages.ContainsKey(name);

    public override void Open()
    {
        base.Open();
        var isOld = _clock.GetUtcNow() - (_checkedAt ?? DateTimeOffset.MinValue) > MaximumAge;
        if (isOld || (IsMissingDistribution && _session.IsRunning(_session.SelectedName!))) _ = CheckAsync(_session.SelectedName);
    }

    protected override EmptyState DescribeEmpty() => EmptyState.Reading;

    protected override string DescribePage()
    {
        if (_isReading) return Strings.CheckingUpdates;
        if (_checkedAt is not { } checkedAt) return Strings.UpdatesNotRead;
        var text = Strings.CheckedAt.With(checkedAt.ToRelativeText(_clock.GetLocalNow()));
        return IsMissingDistribution ? $"{text} · {Strings.UpdatesNeedRunning.With(_session.SelectedName)}" : text;
    }

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        List<RowViewModel> rows = [BuildApp(), .. BuildWsl()];
        rows.AddRange(Tools.Select(t => BuildRow($"tool/{t.Id}", t.Name, ToolLogos.Of(t.Id), Strings.Tool, t.Installed!.Version, t.LatestVersion!, new RelayCommand(() => _installer.Update(t)), job: _installer.FindJob(t.Id))));
        rows.AddRange(Packages.Select(p => BuildRow($"package/{p.Name}", p.Name, null, Strings.KindPackage, p.CurrentVersion, p.NewVersion,
            PackageName.IsValid(p.Name) ? new RelayCommand(() => UpdatePackage(p)) : null, job: _jobs.Find(KeyOf(p.Name)) ?? _jobs.Find(KeyOf(AllPackages)))));
        var updates = rows.Count(r => r.MainAction is not null);
        Badge = updates > 0 ? $"{updates}" : null;
        return rows.Where(r => Matches(r.Name));
    }

    private RowViewModel BuildApp()
    {
        var current = $"{UpdateChecker.CurrentVersion}";
        if (!_edition.UpdatesItself) return BuildRow(AppKey, "Distrodeck", Logo.Distrodeck, Strings.KindApp, current, Strings.UpdatedByStore, null);
        if (_app.Available is not { } release) return BuildRow(AppKey, "Distrodeck", Logo.Distrodeck, Strings.KindApp, current, DescribeLatest(_checker.Latest is not null), null);
        return BuildRow(AppKey, "Distrodeck", Logo.Distrodeck, Strings.KindApp, current, $"{release.Version}", new AsyncRelayCommand(_app.RunAsync), _app.InstallsItself ? null : Strings.Download);
    }

    // wsl --update asks for administrator rights.
    private IEnumerable<RowViewModel> BuildWsl()
    {
        if (_wsl.Installed is not { } installed) return [];
        if (!_wsl.HasUpdate) return [BuildRow(WslKey, "WSL", Logo.Linux, "Windows", installed, DescribeLatest(_wsl.Latest is not null), null)];
        return [BuildRow(WslKey, "WSL", Logo.Linux, "Windows", installed, _wsl.Latest!, _edition.UsesAdministratorRights ? new RelayCommand(UpdateWsl) : null, job: _jobs.Find(WslKey))];
    }

    private string DescribeLatest(bool isKnown)
    {
        if (_isReading) return Strings.CheckingUpdates;
        return isKnown ? Strings.UpToDateVersion : Strings.VersionNotChecked;
    }

    private static RowViewModel BuildRow(string key, string name, Logo? logo, string kind, string current, string next, ICommand? update, string? label = null, ToolJobState? job = null) => new()
    {
        Key = key,
        Name = name,
        Logo = logo,
        Glyph = kind == Strings.KindPackage ? Glyphs.Container : Glyphs.Tools,
        Progress = ToolsViewModel.DescribeJob(job),
        MainAction = update is null ? null : Action(label ?? Strings.Update, Glyphs.Update, update),
        Cells = [new(current, TableCellKind.Code), new(next, char.IsAsciiDigit(next.FirstOrDefault()) ? TableCellKind.Code : TableCellKind.Text), new(kind)],
    };

    private string KeyOf(string package) => $"{_session.SelectedName}/package/{package}";

    private void UpdatePackage(PackageUpdate package)
    {
        if (_session.RequestSelected() is not { } distribution) return;
        _jobs.Add(new ToolJob(KeyOf(package.Name), Strings.UpdateTitle.With(package.Name), distribution, [_tools.BuildPackageUpdate(package.Name)],
            AuditAction.PackagesUpdated, package.Name, $"{distribution}: {package.CurrentVersion} → {package.NewVersion}"));
    }

    private void UpdateAll()
    {
        if (_session.RequestSelected() is not { } distribution) return;
        var tools = Tools.Where(t => !t.IsMajorJump).ToList();
        if (tools.Count == 0 && Packages.Count == 0)
        {
            _notifier.Show(Strings.UpdateAllNothing, NotificationKind.Error);
            return;
        }

        if (!_dialogs.Confirm(Strings.UpdateAllTitle.With(distribution), Strings.UpdateAllMessage.With(tools.Count, Packages.Count), Strings.UpdateAll)) return;
        IEnumerable<ToolJob> jobs = tools.Select(t => _installer.CreateUpdate(distribution, t));
        if (Packages.Count > 0) jobs = jobs.Prepend(new(KeyOf(AllPackages), Strings.UpdateTitle.With(Strings.SystemPackages), distribution, [_tools.BuildPackageUpdate()], AuditAction.PackagesUpdated, distribution));
        _jobs.Add(jobs);
    }

    private void UpdateWsl()
    {
        if (!_dialogs.Confirm(Strings.UpdateTitle.With($"WSL {_wsl.Latest}"), Strings.ShutdownMessage, Strings.Update)) return;
        _audit.ExpectShutdown(WslUpdateTime);
        _jobs.Add(new ToolJob(WslKey, Strings.UpdateTitle.With("WSL"), "", [new TerminalStep("wsl --update", CommandTarget.Windows)], AuditAction.WslUpdated, "WSL", $"{_wsl.Installed} → {_wsl.Latest}"));
    }

    private async Task CheckNowAsync()
    {
        await CheckAsync(_session.RequestSelected(), isForced: true);
    }

    private async Task CheckAsync(string? distribution, bool isForced = false)
    {
        if (_isReading) return;
        _isReading = true;
        Refresh();
        await _notifier.RunAsync(() => Task.WhenAll(_checker.CheckAsync(), _wsl.RefreshAsync(), _tools.RefreshVersionsAsync(isForced), ReadPackagesAsync(distribution)));
        (_isReading, _checkedAt) = (false, _clock.GetLocalNow());
        Refresh();
    }

    private async Task ReadPackagesAsync(string? distribution)
    {
        if (distribution is null || !_session.IsRunning(distribution)) return;
        _packages[distribution] = (_clock.GetUtcNow(), await _tools.GetPackageUpdatesAsync(distribution));
    }
}
