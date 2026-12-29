using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;
using Distrodeck.Presentation.Workspaces;

namespace Distrodeck.Presentation.Activity;

public sealed class ActivityViewModel : LiveListPageViewModel<ActivitySnapshot>
{
    private const double HighCores = 1;

    private readonly IActivityGateway _activity;
    private readonly IContainerGateway _containers;
    private readonly VmWatcher _watcher;
    private readonly ProjectsViewModel _projects;
    private readonly CommandRunner _runner;
    private readonly IDesktop _desktop;
    private readonly IClipboard _clipboard;
    private readonly IDialogService _dialogs;
    private readonly AuditTrail _audit;
    private readonly PageTab _programsTab, _projectsTab, _containersTab;

    public ActivityViewModel(
        IActivityGateway activity, IContainerGateway containers, VmWatcher watcher, ProjectsViewModel projects, CommandRunner runner, IDesktop desktop, IClipboard clipboard, IDialogService dialogs,
        DistributionSession session, AuditTrail audit, Notifier notifier, TimeProvider clock) : base(session, notifier, clock)
    {
        (_activity, _containers, _watcher, _projects, _runner, _desktop, _clipboard, _dialogs, _audit) = (activity, containers, watcher, projects, runner, desktop, clipboard, dialogs, audit);
        _programsTab = new("Programs", Strings.Programs, Glyphs.Program, CreateTable(Strings.Program, new TableColumn(Strings.Project, 1, 130, Strings.Project), actionsWidth: 100));
        _projectsTab = new("Projects", Strings.ActiveProjects, Glyphs.Folder, CreateTable(Strings.Project, new TableColumn(Strings.Processes, 0.5, 110) { StartsDescending = true }, actionsWidth: 180));
        _containersTab = new("Containers", Strings.Containers, Glyphs.Container, CreateTable(Strings.Container, new TableColumn(Strings.Image, 1, 150), actionsWidth: 100));
        Tabs = [_programsTab, _projectsTab, _containersTab];
    }

    public override string Title => Strings.Activity;
    public override string Glyph => Glyphs.Activity;
    public override bool StartsSection => true;
    public override string SearchPrompt => Strings.SearchActivity;
    public override string? FilterLabel => SelectedTab == _programsTab ? Strings.ShowEachProcess : null;

    protected override TimeSpan MaximumAge => TimeSpan.FromSeconds(10);
    protected override bool FollowsChanges => true;
    protected override bool ReadsAhead => true;
    protected override EmptyState EmptyData => SelectedTab == _projectsTab ? new(Glyphs.Folder, Strings.NoActiveProjects) : new(Glyphs.Container, Strings.NoContainers);

    protected override Task<ActivitySnapshot> ReadAsync(string distribution) => _activity.ReadAsync(distribution);

    protected override string DescribeData(ActivitySnapshot data) => Strings.ActivitySubtitle.With(_watcher.Current.MemoryBytes.ToGigabytes(), Percentage(_watcher.Current.Cores));

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        if (Data is null) return [];
        var owners = new ProjectOwners(Session.Workspace.Projects, Session.Workspace.GetProjectsDirectory());
        var programs = IsFilterOn ? ProgramUsage.List(Data.Processes, owners) : ProgramUsage.Group(Data.Processes, owners);
        var projects = ProjectUsage.Summarize(Data.Processes, owners);
        (_programsTab.Count, _projectsTab.Count, _containersTab.Count) = (programs.Count, projects.Count, Data.Containers.Count);
        if (SelectedTab == _projectsTab) return BuildProjects(projects);
        return SelectedTab == _containersTab ? BuildContainers(Data.Containers) : BuildPrograms(programs);
    }

    private IEnumerable<RowViewModel> BuildPrograms(IReadOnlyList<ProgramUsage> programs)
    {
        var largest = programs.Select(p => p.MemoryBytes).DefaultIfEmpty().Max();
        return programs.Where(u => Matches(u.Program.Name, u.Project?.Path) || u.Processes.Any(p => Matches(u.Program.Name, p.Name, p.CommandLine, $"{p.Id}", p.User))).Select(u => BuildProgram(u, largest));
    }

    private RowViewModel BuildProgram(ProgramUsage u, long largest)
    {
        var first = u.Processes[0];
        return new()
        {
            Key = IsFilterOn ? $"process/{first.Id}" : $"program/{u.Program.Name}/{u.Project?.Path}",
            Name = u.Program.Name,
            Glyph = Glyphs.Program,
            Logo = ProgramLogos.Of(u.Program),
            Description = u.Processes.Count > 1 ? Strings.ProcessCount.With(u.Processes.Count) : Strings.ProcessNumber.With(first.Id),
            Hint = first.CommandLine,
            Cells = [Memory(u.MemoryBytes, largest), Processor(u.Cores), new(u.Project?.Name ?? "")],
            Actions = CanEnd(u) ? [Action(Strings.EndProcess, Glyphs.Stop, new AsyncRelayCommand(() => EndAsync(u.Program.Name, u.Processes)))] : [],
            MoreActions =
            [
                Action(Strings.CopyCommand, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(first.CommandLine, Notifier))),
                .. ListFolderActions(first.Directory),
            ],
        };
    }

    private IEnumerable<RowViewModel> BuildProjects(IReadOnlyList<ProjectUsage> projects)
    {
        var largest = projects.Select(p => p.MemoryBytes).DefaultIfEmpty().Max();
        return projects.Where(u => Matches(u.Project.Path)).Select(u => BuildProject(u, largest));
    }

    private RowViewModel BuildProject(ProjectUsage u, long largest)
    {
        var open = new AsyncRelayCommand(() => _projects.OpenInEditorAsync(u.Project));
        return new()
        {
            Key = $"project/{u.Project.Path}",
            Name = u.Project.Name,
            Glyph = Glyphs.Folder,
            Logo = u.Project.Languages.Select(l => LanguageIcons.Of(l).Logo).FirstOrDefault(),
            Description = u.Project.Group.Length > 0 ? u.Project.Group : null,
            Cells = [Memory(u.MemoryBytes, largest), Processor(u.Cores), new($"{u.Processes.Count}", SortValue: u.Processes.Count)],
            PrimaryCommand = open,
            MainAction = Action(Strings.Open, Glyphs.Code, open),
            Actions = [Action(Strings.OpenTerminalHere, Glyphs.Terminal, new AsyncRelayCommand(() => _projects.OpenTerminalAsync(u.Project)))],
            MoreActions = [Action(Strings.EndProjectProcesses, Glyphs.Stop, new AsyncRelayCommand(() => EndAsync(u.Project.Name, u.Processes)))],
        };
    }

    private IEnumerable<RowViewModel> BuildContainers(IReadOnlyList<ContainerUsage> containers)
    {
        var largest = containers.Select(c => c.MemoryBytes).DefaultIfEmpty().Max();
        return containers.Where(c => Matches(c.Name, c.Image)).Select(c => BuildContainer(c, largest));
    }

    private RowViewModel BuildContainer(ContainerUsage c, long largest) => new()
    {
        Key = $"container/{c.Name}",
        Name = c.Name,
        Glyph = Glyphs.Container,
        Logo = ProgramLogos.OfImage(c.Image),
        Cells = [Memory(c.MemoryBytes, largest), Processor(c.Cores), new(c.Image, TableCellKind.Code)],
        Actions =
        [
            Action(Strings.ShowLogs, Glyphs.Log, new AsyncRelayCommand(() => _runner.FollowLogsAsync(c.Engine, c.Name))),
            Action(Strings.Stop, Glyphs.Stop, new AsyncRelayCommand(() => StopAsync(c))),
        ],
    };

    // A narrow window hides the last columns first.
    private static TableViewModel CreateTable(string name, TableColumn last, double actionsWidth) => new(
        name,
        new TableColumn(Strings.Memory, 0.7, 110) { StartsDescending = true },
        new TableColumn(Strings.Cpu, 0.7, 110) { StartsDescending = true },
        last)
    { DefaultSort = (1, true), ActionsWidth = actionsWidth };

    private static TableCell Memory(long bytes, long largest) => new(bytes.ToSize(), TableCellKind.Meter, bytes) { Share = largest > 0 ? (double)bytes / largest : 0 };

    private TableCell Processor(double cores) => new(Percentage(cores), TableCellKind.Meter, cores) { Share = _watcher.ToPercent(cores) / 100, IsHigh = cores >= HighCores };

    private string Percentage(double cores)
    {
        var percent = Math.Min(100, _watcher.ToPercent(cores));
        return percent < 10 ? $"{percent:0.#}%" : $"{percent:0}%";
    }

    // Linux only lets the user end their own programs.
    private bool CanEnd(ProgramUsage u)
    {
        var home = Session.Workspace.Home;
        return home.Length == 0 || u.Processes.All(p => home.EndsWith($"/{p.User}", StringComparison.Ordinal));
    }

    private IEnumerable<ActionViewModel> ListFolderActions(string folder)
    {
        if (folder.Length == 0) yield break;
        yield return Action(Strings.OpenTerminalHere, Glyphs.Terminal, OpenWith((distribution, path) => _desktop.OpenTerminal(distribution, path), folder));
        yield return Action(Strings.OpenInExplorer, Glyphs.OpenFolder, OpenWith(_desktop.OpenFolder, folder));
    }

    private AsyncRelayCommand OpenWith(Action<string, string> open, string folder) => new(async () =>
    {
        if (Session.RequestSelected() is { } distribution) await Notifier.RunAsync(() => open(distribution, folder));
    });

    private Task StopAsync(ContainerUsage c) => ChangeAsync(
        d => _audit.TrackAsync(AuditAction.ContainerStopped, c.Name, () => _containers.StopAsync(d, c.Engine, c.Name), d), Strings.Stopping.With(c.Name), Strings.StoppedDone.With(c.Name));

    private async Task EndAsync(string name, IReadOnlyList<RunningProcess> processes)
    {
        var message = processes.Count > 1 ? $"{Strings.EndProcessesMessage.With(processes.Count)}\n{Strings.EndProcessMessage}" : Strings.EndProcessMessage;
        if (!_dialogs.Confirm(Strings.EndProcessTitle.With(name), message, Strings.EndProcess)) return;
        await ChangeAsync(
            d => _audit.TrackAsync(AuditAction.ProcessEnded, name, () => _activity.EndProcessesAsync(d, [.. processes.Select(p => (p.Id, p.Name))]), $"{d}: {processes[0].CommandLine}"),
            Strings.EndingProcess.With(name), Strings.EndProcessDone.With(name));
    }
}
