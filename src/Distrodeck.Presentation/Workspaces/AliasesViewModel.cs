using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Workspaces;

public sealed class AliasesViewModel : ListPageViewModel
{
    private readonly WorkspaceService _workspaces;
    private readonly DistributionSession _session;
    private readonly IDialogService _dialogs;
    private readonly IClipboard _clipboard;
    private readonly Notifier _notifier;

    public AliasesViewModel(WorkspaceService workspaces, DistributionSession session, IDialogService dialogs, IClipboard clipboard, Notifier notifier)
    {
        (_workspaces, _session, _dialogs, _clipboard, _notifier) = (workspaces, session, dialogs, clipboard, notifier);
        Table = new(Strings.Name, new TableColumn(Strings.Command, 2, 240), new TableColumn(Strings.Description, 1.4, 180), new TableColumn(Strings.Origin, 0.6, 120, Strings.Origin)) { ActionsWidth = 130 };
        MainAction = Action(Strings.NewAlias, Glyphs.Add, new AsyncRelayCommand(() => EditAsync(null, isOwn: false)));
    }

    public override string Title => Strings.Aliases;
    public override string Glyph => Glyphs.Tag;
    public override string SearchPrompt => Strings.SearchAlias;
    public override string FilterLabel => Strings.ShowPluginAliases;

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoAliases, Action: MainAction);
    protected override string DescribePage() => Strings.AliasesSubtitle;

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        var own = _session.Workspace.OwnAliases;
        var ownNames = own.Select(a => a.Name).ToHashSet();
        var others = IsFilterOn ? _session.Workspace.AllAliases.Where(a => !ownNames.Contains(a.Name)) : [];
        return own.Select(a => (Alias: a, IsOwn: true)).Concat(others.Select(a => (Alias: a, IsOwn: false)))
            .Where(x => Matches(x.Alias.Name, x.Alias.Command, x.Alias.Description))
            .Select(x => BuildRow(x.Alias, x.IsOwn));
    }

    private RowViewModel BuildRow(ShellAlias a, bool isOwn)
    {
        var edit = Action(isOwn ? Strings.Edit : Strings.CreateMyVersion, Glyphs.Edit, new AsyncRelayCommand(() => EditAsync(a, isOwn)));
        var delete = Action(Strings.DeleteWithEllipsis, Glyphs.Delete, new AsyncRelayCommand(() => DeleteAsync(a)));
        return new()
        {
            Key = $"{isOwn}/{a.Name}",
            Name = a.Name,
            Glyph = Glyph,
            Cells = [new(a.Command, TableCellKind.Code), new(a.Description), new(isOwn ? Strings.Mine : Strings.FromPlugins)],
            PrimaryCommand = edit.Command,
            Actions = [Action(Strings.CopyCommand, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(a.Command, _notifier))), edit],
            MoreActions = isOwn ? [delete] : [],
        };
    }

    private async Task EditAsync(ShellAlias? alias, bool isOwn)
    {
        var previousName = isOwn ? alias?.Name : null;
        var result = _dialogs.ShowForm(new(isOwn ? Strings.EditAlias : Strings.NewAlias, Strings.Save,
            [new(Strings.Name, alias?.Name ?? ""), new(Strings.Command, alias?.Command ?? ""), new(Strings.Description, alias?.Description ?? "")])
        {
            Validate = r => Validate(r, previousName),
        });
        if (result is not { Values: [var name, var command, var description] }) return;
        await ChangeAsync(d => _workspaces.SaveAliasAsync(d, new(name, command, description), previousName), Strings.AliasSaved.With(name));
    }

    private string? Validate(FormResult form, string? previousName)
    {
        var name = form.Values[0];
        if (AliasFile.Validate(name, form.Values[1]) is { } error) return ErrorDescriber.Describe(error);
        if (name == previousName) return null;
        return _session.Workspace.OwnAliases.Any(a => a.Name == name) ? Strings.AliasNameTaken : null;
    }

    private async Task DeleteAsync(ShellAlias alias)
    {
        if (!_dialogs.Confirm(Strings.DeleteTitle.With(alias.Name), Strings.CannotBeUndone, Strings.Delete)) return;
        await ChangeAsync(d => _workspaces.RemoveAliasAsync(d, alias.Name), Strings.AliasDeleted.With(alias.Name));
    }

    private async Task ChangeAsync(Func<string, Task> change, string done)
    {
        if (_session.RequestSelected() is not { } distribution) return;
        await _notifier.RunAsync(() => change(distribution), Strings.Saving, done);
        Refresh();
    }
}
