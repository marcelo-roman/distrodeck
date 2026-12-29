using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Tools;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Tools;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Tools;

public sealed class ToolsViewModel : ListPageViewModel
{
    private static readonly TimeSpan MaximumAge = TimeSpan.FromHours(1);

    private readonly ToolService _tools;
    private readonly WorkspaceService _workspaces;
    private readonly DistributionSession _session;
    private readonly ToolInstaller _installer;
    private readonly IDesktop _desktop;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;
    private bool _isReading;

    public ToolsViewModel(
        ToolService tools, WorkspaceService workspaces, DistributionSession session, ToolInstaller installer, ToolJobs jobs, IDesktop desktop, Notifier notifier, TimeProvider clock)
    {
        (_tools, _workspaces, _session, _installer, _desktop, _notifier, _clock) = (tools, workspaces, session, installer, desktop, notifier, clock);
        Table = new(Strings.Tool, new TableColumn(Strings.Situation, 0.9, 150, Strings.Situation), new TableColumn(Strings.Version, 1, 150),
            new TableColumn(Strings.Category, 0.8, 130, Strings.Category), new TableColumn(Strings.InstalledBy, 0.9, 150, Strings.InstalledBy))
        { ActionsWidth = 190 };
        HeaderActions = [Action(Strings.ReadAgain, Glyphs.Refresh, new AsyncRelayCommand(ReadAgainAsync))];
        jobs.Changed += (_, _) => Refresh();
    }

    public override string Title => Strings.Tools;
    public override string Glyph => Glyphs.Tools;
    public override string SearchPrompt => Strings.SearchTool;
    public override string FilterLabel => Strings.SystemPackages;

    protected override bool HasData => _session.SelectedName is not null;

    protected override EmptyState DescribeEmpty() => new(Glyphs.Distribution, Strings.NoDistributions) { Logo = Logo.Linux };

    protected override EmptyState DescribeNothingFound() => IsFilterOn ? base.DescribeNothingFound() : new(Glyphs.Search, Strings.NothingFound, Strings.NothingFoundTrySystemPackages,
        Action(Strings.SystemPackages, Glyphs.Tools, new RelayCommand(() => IsFilterOn = true)));

    protected override string DescribePage()
    {
        if (_isReading) return Strings.ReadingVersions;
        return _session.Workspace.ToolsReadAt is { } readAt ? Strings.ToolsSubtitle.With(_session.SelectedName, readAt) : Strings.ToolsNotRead.With(_session.SelectedName);
    }

    public override void Open()
    {
        base.Open();
        var age = _clock.GetLocalNow().DateTime - (_session.Workspace.ToolsReadAt ?? DateTime.MinValue);
        if (_session.SelectedName is { } name && _session.IsRunning(name)) _ = ReadAsync(age > MaximumAge ? name : null);
    }

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        if (_session.SelectedName is not { } distribution) return [];
        var tools = _tools.GetTools(distribution).Where(t => Matches(t.Name, t.Id, ToolTexts.Explain(t.Id))).Select(BuildTool);
        if (!IsFilterOn) return tools;
        return tools.Concat(_tools.GetPackages(distribution).Where(p => Matches(p.Name)).Select(BuildPackage));
    }

    private RowViewModel BuildTool(ToolStatus t) => new()
    {
        Key = t.Id,
        Name = t.Name,
        Glyph = Glyph,
        Logo = ToolLogos.Of(t.Id),
        Description = ToolTexts.Explain(t.Id),
        Progress = DescribeJob(_installer.FindJob(t.Id)),
        MainAction = ChooseMainAction(t),
        MoreActions = [.. ListMoreActions(t)],
        Cells =
        [
            new(DescribeSituation(t), t.IsInstalled ? TableCellKind.Tag : TableCellKind.Text),
            new(DescribeVersion(t), TableCellKind.Code),
            t.Catalog is { } catalog ? new(ToolTexts.Describe(catalog.Category)) : new(Strings.CategoryOther),
            t.Installed is { } installed ? new(ToolTexts.DescribeOrigin(installed)) : TableCell.Empty,
        ],
    };

    private RowViewModel BuildPackage(InstalledTool p) => new()
    {
        Key = $"package/{p.Name}",
        Name = p.Name,
        Glyph = Glyphs.Container,
        Cells = [new(Strings.Installed, TableCellKind.Tag), new(p.Version, TableCellKind.Code), new(Strings.SystemPackages), new(Strings.SystemPackages)],
    };

    private static string DescribeSituation(ToolStatus tool)
    {
        if (!tool.IsInstalled) return Strings.NotInstalled;
        return tool.HasUpdate ? Strings.UpdateAvailable : Strings.Installed;
    }

    private static string DescribeVersion(ToolStatus tool)
    {
        if (tool.Installed is not { } installed) return tool.LatestVersion ?? "";
        return tool.HasUpdate ? $"{installed.Version} → {tool.LatestVersion}" : installed.Version;
    }

    internal static string? DescribeJob(ToolJobState? state) => state switch
    {
        ToolJobState.Waiting => Strings.JobWaiting,
        ToolJobState.Running => Strings.JobRunning,
        ToolJobState.Done => Strings.JobReading,
        _ => null,
    };

    private ActionViewModel? ChooseMainAction(ToolStatus tool)
    {
        if (tool.CanInstall) return Action(Strings.Install, Glyphs.Download, new RelayCommand(() => _installer.Install(tool)));
        return tool.HasUpdate ? Action(Strings.Update, Glyphs.Update, new RelayCommand(() => _installer.Update(tool))) : null;
    }

    private IEnumerable<ActionViewModel> ListMoreActions(ToolStatus tool)
    {
        if (tool is { CanUpdate: true, HasUpdate: false }) yield return Action(Strings.Update, Glyphs.Update, new RelayCommand(() => _installer.Update(tool)));
        if (tool.Catalog is { } catalog) yield return Action(Strings.OpenSite, Glyphs.Globe, new AsyncRelayCommand(() => _notifier.RunAsync(() => _desktop.OpenUrl(catalog.Site))));
        if (tool.CanRemove) yield return Action(Strings.RemoveWithEllipsis, Glyphs.Delete, new RelayCommand(() => _installer.Remove(tool)));
    }

    private async Task ReadAgainAsync()
    {
        if (_session.RequestSelected() is { } distribution) await ReadAsync(distribution, isForced: true);
    }

    private async Task ReadAsync(string? distribution, bool isForced = false)
    {
        if (_isReading) return;
        _isReading = true;
        Refresh();
        await _notifier.RunAsync(() => Task.WhenAll(_tools.RefreshVersionsAsync(isForced), distribution is null ? Task.CompletedTask : _workspaces.RefreshToolsAsync(distribution)));
        _isReading = false;
        Refresh();
    }
}
