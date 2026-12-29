using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Activity;

public sealed class PortsViewModel : LiveListPageViewModel<PortsSnapshot>
{
    private readonly IActivityGateway _activity;
    private readonly IDesktop _desktop;
    private readonly IClipboard _clipboard;
    private readonly IDialogService _dialogs;
    private readonly AuditTrail _audit;

    public PortsViewModel(
        IActivityGateway activity, IDesktop desktop, IClipboard clipboard, IDialogService dialogs, DistributionSession session, AuditTrail audit, Notifier notifier, TimeProvider clock)
        : base(session, notifier, clock)
    {
        (_activity, _desktop, _clipboard, _dialogs, _audit) = (activity, desktop, clipboard, dialogs, audit);
        Table = new(Strings.Port, new TableColumn(Strings.Program, 1, 160, Strings.Program), new TableColumn(Strings.Folder, 1.6, 200)) { ActionsWidth = 170, DefaultSort = (0, false) };
    }

    public override string Title => Strings.Ports;
    public override string Glyph => Glyphs.Port;
    public override string SearchPrompt => Strings.SearchPort;
    public override string FilterLabel => Strings.ShowSystemPorts;

    protected override TimeSpan MaximumAge => TimeSpan.FromSeconds(15);
    protected override bool FollowsChanges => true;
    protected override bool ReadsAhead => true;
    protected override EmptyState EmptyData => new(Glyph, Strings.NoPorts);

    protected override Task<PortsSnapshot> ReadAsync(string distribution) => _activity.ReadPortsAsync(distribution);

    protected override string DescribeData(PortsSnapshot data) => data.Address.Length > 0 ? Strings.PortsSubtitle.With(Session.SelectedName, data.Address) : "";

    protected override IEnumerable<RowViewModel> BuildRows() => (Data?.Ports ?? [])
        .Where(p => (IsFilterOn || !p.IsSystem) && Matches($"{p.Number}", p.DisplayName, p.Container, p.Directory))
        .Select(BuildRow);

    private RowViewModel BuildRow(ListeningPort p)
    {
        var address = $"http://localhost:{p.Number}";
        var open = Action(Strings.OpenInBrowser, Glyphs.Globe, new AsyncRelayCommand(() => Notifier.RunAsync(() => _desktop.OpenUrl(address))));
        var copy = Action(Strings.CopyAddress, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(address, Notifier)));
        ActionViewModel[] copies = Data is { Address.Length: > 0 } data ? [copy, CopyExternal($"http://{data.Address}:{p.Number}")] : [copy];
        var end = Action(Strings.EndProcess, Glyphs.Stop, new AsyncRelayCommand(() => EndAsync(p)));
        return new()
        {
            Key = $"{p.Number}/{p.Program}",
            Name = $"{p.Number}",
            Glyph = Glyph,
            NameOrder = p.Number,
            Cells = [new(p.Container is { } container ? Strings.ContainerName.With(container) : p.DisplayName), new(p.Directory, TableCellKind.Code)],
            PrimaryCommand = open.Command,
            MainAction = open with { Label = Strings.Open },
            MoreActions = p.ProcessId is null || p.Container is not null || p.IsSystem ? copies : [.. copies, end],
        };
    }

    private ActionViewModel CopyExternal(string address) =>
        Action(Strings.CopyAddressWithIp, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(address, Notifier)));

    private async Task EndAsync(ListeningPort p)
    {
        if (!_dialogs.Confirm(Strings.EndProcessTitle.With(p.DisplayName), Strings.EndProcessMessage, Strings.EndProcess)) return;
        await ChangeAsync(d => _audit.TrackAsync(AuditAction.ProcessEnded, p.DisplayName, () => _activity.EndProcessesAsync(d, [(p.ProcessId!.Value, p.Program)]), d), Strings.EndingProcess.With(p.DisplayName), Strings.EndProcessDone.With(p.DisplayName));
    }
}
