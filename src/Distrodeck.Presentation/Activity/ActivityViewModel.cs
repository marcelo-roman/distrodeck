using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Workspaces;

namespace Distrodeck.Presentation.Activity;

public sealed class ActivityViewModel(
    IActivityGateway activity, IContainerGateway containers, ProjectsViewModel projects, IDialogService dialogs, DistributionSession session, AuditTrail audit, Notifier notifier, TimeProvider clock)
    : LiveListPageViewModel<ActivitySnapshot>(session, notifier, clock)
{
    private const double BusyCores = 0.5;

    public override string Title => Strings.Activity;
    public override string Glyph => Glyphs.Activity;
    public override bool StartsSection => true;
    public override string SearchPrompt => Strings.SearchActivity;
    public override string FilterLabel => Strings.OrderByProcessor;

    protected override TimeSpan MaximumAge => TimeSpan.FromSeconds(10);
    protected override bool FollowsChanges => true;

    protected override Task<ActivitySnapshot> ReadAsync(string distribution) => activity.ReadAsync(distribution);

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        if (Data is null) return [];
        var byProject = ProjectUsage.Summarize(Data.Processes, Session.Workspace.Projects, Session.Workspace.GetProjectsDirectory());
        return Sort(byProject, u => u.MemoryBytes, u => u.Cores).Where(u => Matches(u.Project.Path)).Select(BuildProject)
            .Concat(Sort(Data.Containers, c => c.MemoryBytes, c => c.Cores).Where(c => Matches(c.Name)).Select(BuildContainer))
            .Concat(Sort(Data.Processes, p => p.MemoryBytes, p => p.Cores).Where(p => Matches(p.DisplayName, p.CommandLine, p.Id.ToString())).Select(BuildProcess));
    }

    private IEnumerable<TItem> Sort<TItem>(IEnumerable<TItem> items, Func<TItem, long> memory, Func<TItem, double> cores) =>
        IsFilterOn ? items.OrderByDescending(cores) : items.OrderByDescending(memory);

    private RowViewModel BuildProject(ProjectUsage u) => new()
    {
        Key = $"project/{u.Project.Path}",
        Name = u.Project.Name,
        Glyph = Glyphs.Folder,
        Group = Strings.ByProject,
        Description = Strings.ProcessCount.With(u.ProcessCount),
        Detail = Usage(u.MemoryBytes, u.Cores),
        Badge = DescribeLoad(u.Cores),
        PrimaryCommand = new AsyncRelayCommand(() => projects.OpenInEditorAsync(u.Project)),
    };

    private RowViewModel BuildContainer(ContainerUsage c) => new()
    {
        Key = $"container/{c.Name}",
        Name = c.Name,
        Glyph = Glyphs.Container,
        Group = Strings.Containers,
        Detail = Usage(c.MemoryBytes, c.Cores),
        Badge = DescribeLoad(c.Cores),
        Actions = [Action(Strings.Stop, Glyphs.Stop, new AsyncRelayCommand(() =>
            ChangeAsync(d => audit.TrackAsync(AuditAction.ContainerStopped, c.Name, () => containers.StopAsync(d, c.Engine, c.Name), d), Strings.Stopping.With(c.Name), Strings.StoppedDone.With(c.Name))))],
    };

    private RowViewModel BuildProcess(RunningProcess p) => new()
    {
        Key = $"process/{p.Id}",
        Name = p.DisplayName,
        Glyph = Glyphs.Program,
        Group = Strings.Programs,
        Code = p.CommandLine,
        Detail = Usage(p.MemoryBytes, p.Cores),
        Badge = DescribeLoad(p.Cores),
        MoreActions = [Action(Strings.EndProcess, Glyphs.Stop, new AsyncRelayCommand(() => EndAsync(p)))],
    };

    private static string Usage(long memory, double cores) => $"{memory.ToSize()} · {cores * 100:0}% CPU";

    private static string? DescribeLoad(double cores) => cores >= BusyCores ? Strings.Busy : null;

    private async Task EndAsync(RunningProcess p)
    {
        if (!dialogs.Confirm(Strings.EndProcessTitle.With(p.DisplayName), Strings.EndProcessMessage, Strings.EndProcess)) return;
        await ChangeAsync(d => audit.TrackAsync(AuditAction.ProcessEnded, p.DisplayName, () => activity.EndProcessAsync(d, p.Id, p.Name), $"{d}: {p.CommandLine}"), Strings.EndingProcess.With(p.DisplayName), Strings.EndProcessDone.With(p.DisplayName));
    }
}
