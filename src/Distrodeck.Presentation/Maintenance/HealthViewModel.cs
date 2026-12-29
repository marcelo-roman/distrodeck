using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Maintenance;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Maintenance;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Maintenance;

public sealed class HealthViewModel(
    IMaintenanceGateway maintenance, IVmConfiguration configuration, IDiskSpace diskSpace, IDialogService dialogs, DistributionSession session, AuditTrail audit, Notifier notifier, TimeProvider clock)
    : LiveListPageViewModel<IReadOnlyList<HealthFinding>>(session, notifier, clock)
{
    public override string Title => Strings.Health;
    public override string Glyph => Glyphs.Health;
    public override string SearchPrompt => Strings.SearchHealth;

    protected override async Task<IReadOnlyList<HealthFinding>> ReadAsync(string distribution)
    {
        var facts = await maintenance.ReadHealthAsync(distribution);
        var disk = Session.All.First(d => d.Name == distribution).DiskPath;
        return HealthRules.Evaluate(facts, Clock.GetUtcNow(), diskSpace.GetVolume(disk).FreeBytes, configuration.ReadLimits());
    }

    protected override string DescribePage()
    {
        if (Data is null) return "";
        var problems = Data.Count(f => !f.IsHealthy);
        return problems > 0 ? Strings.HealthProblems.With(problems) : Strings.HealthGood;
    }

    protected override IEnumerable<RowViewModel> BuildRows() => (Data ?? [])
        .OrderBy(f => f.IsHealthy)
        .Select(BuildRow)
        .Where(r => Matches(r.Name, r.Description));

    private RowViewModel BuildRow(HealthFinding f)
    {
        var (title, advice) = Describe(f.Topic);
        return new()
        {
            Key = $"{f.Topic}",
            Name = title,
            Glyph = f.IsHealthy ? Glyphs.Success : Glyphs.Warning,
            Group = f.IsHealthy ? Strings.HealthGroupGood : Strings.HealthGroupProblems,
            Description = f.IsHealthy ? null : advice,
            Detail = f.Detail.Length > 0 ? f.Detail : null,
            Actions = f.CanRepair ? [Action(Strings.Repair, Glyphs.Tools, new AsyncRelayCommand(() => RepairAsync(f.Topic, title)))] : [],
        };
    }

    private static (string Title, string Advice) Describe(HealthTopic topic) => topic switch
    {
        HealthTopic.Dns => (Strings.HealthDns, Strings.HealthDnsAdvice),
        HealthTopic.Clock => (Strings.HealthClock, Strings.HealthClockAdvice),
        HealthTopic.Services => (Strings.HealthServices, Strings.HealthServicesAdvice),
        HealthTopic.Interop => (Strings.HealthInterop, Strings.HealthInteropAdvice),
        HealthTopic.Docker => (Strings.HealthDocker, Strings.HealthDockerAdvice),
        HealthTopic.FileWatchers => (Strings.HealthWatchers, Strings.HealthWatchersAdvice),
        HealthTopic.DiskInside => (Strings.HealthDiskInside, Strings.HealthDiskInsideAdvice),
        HealthTopic.DiskOnWindows => (Strings.HealthDiskWindows, Strings.HealthDiskWindowsAdvice),
        HealthTopic.WindowsFolders => (Strings.HealthMnt, Strings.HealthMntAdvice),
        _ => (Strings.HealthMemory, Strings.HealthMemoryAdvice),
    };

    private async Task RepairAsync(HealthTopic topic, string title)
    {
        if (!dialogs.Confirm(Strings.RepairTitle.With(title), Strings.RepairMessage, Strings.Repair)) return;
        await ChangeAsync(d => audit.TrackAsync(AuditAction.Repaired, title, () => maintenance.RepairAsync(d, topic), d), Strings.Repairing, Strings.RepairDone);
    }
}
