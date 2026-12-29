using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Maintenance;
using Distrodeck.Application.Product;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Distributions;
using Distrodeck.Domain.Maintenance;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Maintenance;

public sealed class CleanupViewModel(
    IMaintenanceGateway maintenance, DistributionService distributions, IDialogService dialogs, DistributionSession session, AuditTrail audit, AppEdition edition, Notifier notifier, TimeProvider clock)
    : LiveListPageViewModel<CleanupReport>(session, notifier, clock)
{
    private const long SmallestItem = 20 << 20;

    public override string Title => Strings.Cleanup;
    public override string Glyph => Glyphs.Cleanup;
    public override string SearchPrompt => Strings.SearchCleanup;

    protected override EmptyState EmptyData => new(Glyph, Strings.NothingToClean);

    protected override Task<CleanupReport> ReadAsync(string distribution) => maintenance.FindReclaimableAsync(distribution, Session.Workspace.ProjectsFolder);

    protected override string DescribeData(CleanupReport data) =>
        Strings.CleanupSubtitle.With(Items.Sum(i => i.Bytes).ToSize());

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        if (Data is null) return [];
        var rows = Items.OrderBy(i => i.ProjectPath is not null).Select(BuildItem);
        if (Session.All.FirstOrDefault(d => d.Name == Session.SelectedName) is { } distribution) rows = rows.Prepend(BuildDisk(distribution, Data.UsedBytes));
        return rows.Where(r => Matches(r.Name, r.Description));
    }

    private IEnumerable<CleanupItem> Items => (Data?.Items ?? []).Where(i => i.Bytes >= SmallestItem || i.IsClutter);

    private RowViewModel BuildDisk(Distribution d, long usedBytes)
    {
        var compact = Action(Strings.Compact, Glyphs.Compact, new AsyncRelayCommand(() => CompactAsync(d)));
        return new()
        {
            Key = "disk",
            Name = Strings.VirtualDisk,
            Glyph = Glyphs.Disk,
            Group = Strings.VirtualDisk,
            Description = Strings.VirtualDiskUse.With(d.DiskBytes.ToSize(), usedBytes.ToSize()),
            Detail = Math.Max(0, d.DiskBytes - usedBytes).ToSize(),
            Actions = edition.UsesAdministratorRights ? [compact] : [],
        };
    }

    private RowViewModel BuildItem(CleanupItem item)
    {
        var name = item.ProjectPath ?? DescribeCache(item.Id);
        return new()
        {
            Key = item.Id,
            Name = name,
            Glyph = item.ProjectPath is null ? Glyphs.Cleanup : Glyphs.Folder,
            Group = item.ProjectPath is null ? Strings.Caches : Strings.IdleProjects,
            Description = Explain(item),
            Detail = item.Bytes.ToSize(),
            Actions = [Action(Strings.Clean, Glyphs.Delete, new AsyncRelayCommand(() => CleanAsync(item, name)))],
        };
    }

    private static string? Explain(CleanupItem item) => item.Id switch
    {
        "nuget" => Strings.NugetCacheDetail,
        "zone-identifier" => Strings.WindowsMarksDetail,
        _ => item.ProjectPath is null ? null : Strings.IdleProjectDetail.With(CleanupItem.IdleProjectDays),
    };

    private static string DescribeCache(string id) => id switch
    {
        "docker-build" => Strings.CacheDockerBuild,
        "docker-images" => Strings.CacheDockerImages,
        "zone-identifier" => Strings.WindowsMarks,
        "apt" => Strings.CacheApt,
        "journal" => Strings.CacheJournal,
        "go-build" => Strings.CacheOf.With("Go (build)"),
        "go-mod" => Strings.CacheOf.With("Go (modules)"),
        "nuget" => Strings.CacheOf.With("NuGet"),
        _ => Strings.CacheOf.With(id),
    };

    private async Task CleanAsync(CleanupItem item, string name)
    {
        if (!dialogs.Confirm(Strings.CleanTitle.With(name), Strings.CleanMessage.With(item.Bytes.ToSize()), Strings.Clean)) return;
        await ChangeAsync(d => audit.TrackAsync(AuditAction.Cleaned, name, () => maintenance.CleanAsync(d, item, Session.Workspace.ProjectsFolder), $"{d}: {item.Bytes.ToSize()}"), Strings.Cleaning.With(name), Strings.CleanDone.With(name));
    }

    private async Task CompactAsync(Distribution d)
    {
        if (!dialogs.Confirm(Strings.CompactTitle, Strings.CompactMessage, Strings.ShutdownAndContinue)) return;
        var succeeded = await Notifier.RunOperationAsync(() => distributions.CompactAsync(d), Strings.Compacting.With(d.Name));
        await Session.RefreshAsync();
        var bytes = Session.All.FirstOrDefault(x => x.Name == d.Name)?.DiskBytes ?? d.DiskBytes;
        if (succeeded) Notifier.Show(d.DiskBytes > bytes ? Strings.CompactDone.With((d.DiskBytes - bytes).ToSize()) : Strings.CompactNothing);
    }
}
