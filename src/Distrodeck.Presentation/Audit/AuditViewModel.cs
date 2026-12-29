using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Audit;

public sealed class AuditViewModel : ListPageViewModel
{
    private readonly AuditTrail _audit;
    private readonly ITextFiles _files;
    private readonly ISettingsStore _settings;
    private readonly IDialogService _dialogs;
    private readonly IClipboard _clipboard;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;
    private volatile bool _isOutdated;

    public AuditViewModel(AuditTrail audit, ITextFiles files, ISettingsStore settings, IDialogService dialogs, IClipboard clipboard, Notifier notifier, TimeProvider clock)
    {
        (_audit, _files, _settings, _dialogs, _clipboard, _notifier, _clock) = (audit, files, settings, dialogs, clipboard, notifier, clock);
        Table = new(Strings.AuditEvent, new TableColumn(Strings.When, 0.7, 150), new TableColumn(Strings.Result, 0.6, 130, Strings.Result),
            new TableColumn(Strings.Origin, 0.7, 150, Strings.Origin), new TableColumn(Strings.Duration, 0.4, 100))
        { ActionsWidth = 60, DefaultSort = (1, true) };
        HeaderActions =
        [
            Action(Strings.ExportWithEllipsis, Glyphs.Export, new AsyncRelayCommand(ExportAsync)),
            Action(Strings.ClearHistoryWithEllipsis, Glyphs.Delete, new RelayCommand(Clear)),
        ];
        audit.Changed += (_, _) => _isOutdated = true;
    }

    public override string Title => Strings.Audit;
    public override string Glyph => Glyphs.History;
    public override string SearchPrompt => Strings.SearchAudit;

    public override void OnSampled(bool isWindowActive)
    {
        if (_isOutdated) Refresh();
    }

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoAudit);

    protected override string DescribePage() => Strings.AuditSubtitle.With(_settings.Current.AuditDays);

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        _isOutdated = false;
        return Find().Select((e, index) => BuildRow(e, index));
    }

    private IEnumerable<AuditEntry> Find() => _audit.Entries.Where(e => Matches(AuditTexts.Describe(e), e.Detail, e.Error));

    private RowViewModel BuildRow(AuditEntry e, int index) => new()
    {
        Key = $"{e.At:O}/{index}",
        Name = AuditTexts.Describe(e),
        Glyph = AuditTexts.GlyphOf(e.Outcome),
        Description = string.Join(" · ", new[] { e.Detail, e.Error }.Where(t => t.Length > 0)) is { Length: > 0 } text ? text : null,
        Cells =
        [
            new(e.At.ToRelativeText(_clock.GetLocalNow()), SortValue: e.At),
            new(AuditTexts.Describe(e.Outcome), TableCellKind.Tag),
            new(AuditTexts.Describe(e.Origin)),
            new(e.Seconds > 0 ? e.Seconds.ToDuration() : "", SortValue: e.Seconds),
        ],
        MoreActions = [Action(Strings.CopyDetails, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(DescribeInFull(e), _notifier)))],
    };

    private static string DescribeInFull(AuditEntry e) =>
        string.Join('\n', new[] { $"{e.At:g} · {AuditTexts.Describe(e)} · {AuditTexts.Describe(e.Outcome)}", e.Detail, e.Error }.Where(t => t.Length > 0));

    private async Task ExportAsync()
    {
        if (_dialogs.PickFileToSave(Strings.CsvFilter, $"distrodeck-{_clock.GetLocalNow():yyyy-MM-dd}.csv") is not { } path) return;
        await _notifier.RunAsync(() => _files.Save(path, AuditCsv.Write(Find())), Strings.ExportDone.With(path));
    }

    private void Clear()
    {
        if (!_dialogs.Confirm(Strings.ClearHistoryTitle, Strings.CannotBeUndone, Strings.Delete)) return;
        _audit.Clear();
        Refresh();
    }
}
