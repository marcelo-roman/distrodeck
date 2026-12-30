using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Sessions;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Sessions;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Sessions;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Workspaces;

public sealed class ProjectsViewModel : ListPageViewModel
{
    private readonly DistributionSession _session;
    private readonly WorkspaceService _workspaces;
    private readonly ISettingsStore _settings;
    private readonly CommandRunner _runner;
    private readonly SessionActions _sessions;
    private readonly IDesktop _desktop;
    private readonly IDialogService _dialogs;
    private readonly IClipboard _clipboard;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;
    private string _shownSessions = "";

    public ProjectsViewModel(
        DistributionSession session, WorkspaceService workspaces, ISettingsStore settings, CommandRunner runner, SessionActions sessions, IDesktop desktop, IDialogService dialogs, IClipboard clipboard, Notifier notifier, TimeProvider clock)
    {
        (_session, _workspaces, _settings, _runner, _sessions, _desktop, _dialogs, _clipboard, _notifier, _clock) = (session, workspaces, settings, runner, sessions, desktop, dialogs, clipboard, notifier, clock);
        Table = new(
            Strings.Repository,
            new TableColumn(Strings.Language, 0.3, 115, Strings.Language),
            new TableColumn("Branch", 1, 130, "Branch"),
            new TableColumn(Strings.LastUsed, 0.6, 120) { StartsDescending = true },
            new TableColumn(Strings.Folder, 0.8, 140, Strings.Folder))
        { DefaultSort = (3, true), ActionsWidth = 208 };
        HeaderActions =
        [
            Action(Strings.ReadAgain, Glyphs.Refresh, new AsyncRelayCommand(ReadAgainAsync)),
            Action(Strings.ProjectsFolderWithEllipsis, Glyphs.Folder, new AsyncRelayCommand(ChangeFolderAsync)),
        ];
    }

    public override string Title => Strings.Projects;
    public override string Glyph => Glyphs.Folder;
    public override bool StartsSection => true;
    public override string SearchPrompt => Strings.SearchProject;

    public override void Open()
    {
        base.Open();
        _ = _session.RefreshWorkspaceIfOldAsync();
    }

    // A session also changes when one of its commands ends and when WSL turns off.
    public override void OnSampled(bool isWindowActive)
    {
        if (SummarizeSessions() != _shownSessions) Refresh();
    }

    public Task OpenTerminalAsync(Project project) => OpenAsync(project, (distribution, path) => _desktop.OpenTerminal(distribution, path, project.Name));

    public Task OpenInEditorAsync(Project project) =>
        OpenAsync(project, _desktop.OpenEditor, Strings.OpeningEditor.With(project.Name));

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoProjects.With(_session.Workspace.ProjectsFolder), Strings.NoProjectsText);

    protected override string DescribePage() => Strings.ProjectsSubtitle.With(_session.Workspace.Projects.Count(p => p.IsRepository), _session.SelectedName);

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        if (_session.SelectedName is not { } distribution) return [];
        _shownSessions = SummarizeSessions();
        var parents = _session.Workspace.Projects.Select(p => p.Group).ToHashSet();
        var projects = _session.Workspace.Projects.Where(p => p.IsRepository || !parents.Contains(p.Path)).ToList();
        var places = projects.Select(p => PlaceOf(distribution, p)).ToHashSet();
        return
        [
            .. projects.Where(p => Matches([p.Path, p.Branch, .. p.Languages])).Select(p => BuildRow(p, PlaceOf(distribution, p))),
            .. _sessions.ListOpen(distribution).Where(o => !places.Contains(o.Place) && Matches(o.Place.Name)).Select(o => BuildRowWithoutProject(o.Place, o.Session)),
        ];
    }

    private SessionPlace PlaceOf(string distribution, Project project) => new(distribution, _session.Workspace.GetProjectDirectory(project));

    private string SummarizeSessions() => _session.SelectedName is { } distribution ? _sessions.Summarize(distribution) : "";

    private RowViewModel BuildRow(Project p, SessionPlace place)
    {
        var edit = Action(Strings.OpenInEditor.With(ProgramNames.Describe(_settings.Current.Editor)), Glyphs.Code, new AsyncRelayCommand(() => OpenInEditorAsync(p)));
        return new()
        {
            Key = p.Path,
            Name = p.Name,
            Glyph = Glyph,
            Description = _sessions.Describe(place),
            Progress = _sessions.ProgressOf(place),
            PrimaryCommand = edit.Command,
            MainAction = edit with { Label = Strings.Open },
            Cells =
            [
                new(string.Join(", ", p.Languages), TableCellKind.Icons, FilterValues: p.Languages) { Icons = [.. p.Languages.Select(LanguageIcons.Of)] },
                p.IsRepository ? new(p.Branch, TableCellKind.Tag) : new(Strings.NoGit),
                p.LastUsedAt is { } usedAt ? new(usedAt.ToRelativeText(_clock.GetLocalNow()), SortValue: usedAt) : new("", SortValue: DateTimeOffset.MinValue),
                new(p.Group.Length > 0 ? p.Group : _session.Workspace.ProjectsFolder),
            ],
            Actions = [.. _sessions.BuildMain(place, Refresh), Action(Strings.OpenTerminalHere, Glyphs.Terminal, new AsyncRelayCommand(() => OpenTerminalAsync(p)))],
            MoreActions =
            [
                .. _sessions.BuildMenu(place, Refresh),
                .. (p.Commands ?? []).Select(c => Action(c, Glyphs.Play, new AsyncRelayCommand(() => RunAsync(p, c)))),
                Action(Strings.OpenInExplorer, Glyphs.OpenFolder, new AsyncRelayCommand(() => OpenAsync(p, _desktop.OpenFolder))),
                Action(Strings.CopyPath, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(_session.Workspace.GetProjectDirectory(p), _notifier))),
            ],
        };
    }

    // The repository was renamed or removed, or the folder of the repositories changed, and what its session started may still be running.
    private RowViewModel BuildRowWithoutProject(SessionPlace place, OpenSession open) => new()
    {
        Key = place.Directory,
        Name = place.Name,
        Glyph = Glyph,
        Description = _sessions.Describe(place),
        Progress = _sessions.ProgressOf(place),
        Cells =
        [
            new("", TableCellKind.Icons),
            new(Strings.RepositoryNotFound),
            new(open.LastStartAt.ToRelativeText(_clock.GetLocalNow()), SortValue: open.LastStartAt),
            new(place.Directory),
        ],
        Actions = _sessions.BuildMain(place, Refresh),
    };

    private async Task ReadAgainAsync()
    {
        if (_session.RequestSelected() is not { } distribution) return;
        await _notifier.RunAsync(() => _workspaces.RefreshAsync(distribution), Strings.Reading, Strings.ListUpdated);
        Refresh();
    }

    private async Task ChangeFolderAsync()
    {
        if (_session.RequestSelected() is not { } distribution) return;
        var workspace = _session.Workspace;
        var result = _dialogs.ShowForm(new(Strings.ProjectsFolderTitle, Strings.Save, [new(Strings.ProjectsFolderIn.With(distribution), workspace.ProjectsFolder)])
        {
            Validate = r => ProjectsFolder.IsValid(ProjectsFolder.Normalize(r.Values[0]), workspace.Home) ? null : Strings.ProjectsFolderInvalid,
        });
        if (result is not { Values: [var folder] }) return;
        await _notifier.RunAsync(() => _workspaces.ChangeProjectsFolderAsync(distribution, ProjectsFolder.Normalize(folder)), Strings.Reading, Strings.ListUpdated);
        Refresh();
    }

    private Task RunAsync(Project project, string command) =>
        _runner.RunAsync(new($"{project.Name}: {command}", ProjectCommands.InDirectory(_session.Workspace.GetProjectDirectory(project), command)));

    private async Task OpenAsync(Project project, Action<string, string> open, string? done = null)
    {
        if (_session.RequestSelected() is not { } distribution) return;
        await _notifier.RunAsync(() => open(distribution, _session.Workspace.GetProjectDirectory(project)), done);
    }
}
