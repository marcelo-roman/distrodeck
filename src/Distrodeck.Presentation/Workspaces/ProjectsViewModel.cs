using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Workspaces;

public sealed class ProjectsViewModel : ListPageViewModel
{
    private readonly DistributionSession _session;
    private readonly WorkspaceService _workspaces;
    private readonly ISettingsStore _settings;
    private readonly CommandRunner _runner;
    private readonly IDesktop _desktop;
    private readonly IDialogService _dialogs;
    private readonly IClipboard _clipboard;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;

    public ProjectsViewModel(
        DistributionSession session, WorkspaceService workspaces, ISettingsStore settings, CommandRunner runner, IDesktop desktop, IDialogService dialogs, IClipboard clipboard, Notifier notifier, TimeProvider clock)
    {
        (_session, _workspaces, _settings, _runner, _desktop, _dialogs, _clipboard, _notifier, _clock) = (session, workspaces, settings, runner, desktop, dialogs, clipboard, notifier, clock);
        Table = new(Strings.Repository, new TableColumn("Branch", 1, 150, "Branch"), new TableColumn(Strings.LastUsed, 0.7, 130),
            new TableColumn(Strings.Folder, 0.8, 140, Strings.Folder), new TableColumn(Strings.Language, 0.8, 130, Strings.Language))
        { DefaultSort = (2, true), ActionsWidth = 200 };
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

    public Task OpenInEditorAsync(Project project) =>
        OpenAsync(project, _desktop.OpenEditor, Strings.OpeningEditor.With(project.Name));

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoProjects.With(_session.Workspace.ProjectsFolder), Strings.NoProjectsText);

    protected override string DescribePage() => Strings.ProjectsSubtitle.With(_session.Workspace.Projects.Count(p => p.IsRepository), _session.SelectedName);

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        var projects = _session.Workspace.Projects;
        var parents = projects.Select(p => p.Group).ToHashSet();
        return projects
            .Where(p => (p.IsRepository || !parents.Contains(p.Path)) && Matches([p.Path, p.Branch, .. p.Languages]))
            .Select(BuildRow);
    }

    private RowViewModel BuildRow(Project p)
    {
        var edit = Action(Strings.OpenInEditor.With(ProgramNames.Describe(_settings.Current.Editor)), Glyphs.Code, new AsyncRelayCommand(() => OpenInEditorAsync(p)));
        return new()
        {
            Key = p.Path,
            Name = p.Name,
            Glyph = Glyph,
            PrimaryCommand = edit.Command,
            MainAction = edit with { Label = Strings.Open },
            Cells =
            [
                p.IsRepository ? new(p.Branch, TableCellKind.Tag) : new(Strings.NoGit),
                p.LastUsedAt is { } usedAt ? new(usedAt.ToRelativeText(_clock.GetLocalNow()), SortValue: usedAt) : new("", SortValue: DateTimeOffset.MinValue),
                new(p.Group.Length > 0 ? p.Group : _session.Workspace.ProjectsFolder),
                new(string.Join(", ", p.Languages), FilterValues: p.Languages),
            ],
            Actions = [Action(Strings.OpenTerminalHere, Glyphs.Terminal, new AsyncRelayCommand(() => OpenAsync(p, (name, path) => _desktop.OpenTerminal(name, path, p.Name))))],
            MoreActions =
            [
                .. (p.Commands ?? []).Select(c => Action(c, Glyphs.Play, new AsyncRelayCommand(() => RunAsync(p, c)))),
                Action(Strings.OpenInExplorer, Glyphs.OpenFolder, new AsyncRelayCommand(() => OpenAsync(p, _desktop.OpenFolder))),
                Action(Strings.CopyPath, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(_session.Workspace.GetProjectDirectory(p), _notifier))),
            ],
        };
    }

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
