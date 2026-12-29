using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Commands;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Commands;

public sealed class CommandsViewModel : ListPageViewModel
{
    private static readonly CommandTarget[] Targets = [CommandTarget.Linux, CommandTarget.Root, CommandTarget.Windows];

    private readonly CommandService _commands;
    private readonly CommandRunner _runner;
    private readonly AuditTrail _audit;
    private readonly IDialogService _dialogs;
    private readonly IClipboard _clipboard;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;

    public CommandsViewModel(CommandService commands, CommandRunner runner, AuditTrail audit, IDialogService dialogs, IClipboard clipboard, Notifier notifier, TimeProvider clock)
    {
        (_commands, _runner, _audit, _dialogs, _clipboard, _notifier, _clock) = (commands, runner, audit, dialogs, clipboard, notifier, clock);
        MainAction = Action(Strings.NewCommand, Glyphs.Add, new RelayCommand(() => Edit(null)));
        Table = new(Strings.Name, new TableColumn(Strings.Command, 1.6, 240), new TableColumn(Strings.Group, 0.6, 110, Strings.Group),
            new TableColumn(Strings.RunsIn, 0.7, 130, Strings.RunsIn), new TableColumn(Strings.LastRun, 0.9, 170))
        { ActionsWidth = 210 };
    }

    public override string Title => Strings.Commands;
    public override string Glyph => Glyphs.Terminal;
    public override string SearchPrompt => Strings.SearchCommand;

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoCommands, Action: MainAction);

    protected override IEnumerable<RowViewModel> BuildRows()
    {
        var runs = _audit.Entries.Where(e => e.Action is AuditAction.CommandRun).DistinctBy(e => (e.Target, e.Detail)).ToDictionary(e => (e.Target, e.Detail));
        return _commands.Commands.Where(c => Matches(c.Name, c.Text, c.Description, c.Group)).Select(c => BuildRow(c, runs.GetValueOrDefault((c.Name, c.Text))));
    }

    private RowViewModel BuildRow(SavedCommand c, AuditEntry? lastRun)
    {
        var run = Action(Strings.Run, Glyphs.Play, new AsyncRelayCommand(() => _runner.RunAsync(c)));
        var favorite = Action(c.IsFavorite ? Strings.RemoveFromHome : Strings.ShowOnHome, c.IsFavorite ? Glyphs.StarFilled : Glyphs.Star,
            new RelayCommand(() => Save(c with { IsFavorite = !c.IsFavorite }, c)));
        return new()
        {
            Key = $"{c.Group}/{c.Name}",
            Name = c.Name,
            Glyph = c.Target is CommandTarget.Windows ? Glyphs.Distribution : Glyph,
            Description = c.Description.Length > 0 ? c.Description : null,
            PrimaryCommand = run.Command,
            MainAction = run,
            Actions = [favorite],
            Cells =
            [
                new(c.Text, TableCellKind.Code),
                new(c.Group),
                new(Describe(c.Target)),
                lastRun is null ? new(Strings.NeverRun, SortValue: DateTimeOffset.MinValue) : new(DescribeRun(lastRun), SortValue: lastRun.At),
            ],
            MoreActions =
            [
                Action(Strings.Copy, Glyphs.Copy, new RelayCommand(() => _clipboard.CopyAndNotify(c.Text, _notifier))),
                Action(Strings.Edit, Glyphs.Edit, new RelayCommand(() => Edit(c))),
                Action(Strings.Duplicate, Glyphs.Add, new RelayCommand(() => Edit(c, isCopy: true))),
                Action(Strings.DeleteWithEllipsis, Glyphs.Delete, new RelayCommand(() => Delete(c))),
            ],
        };
    }

    private string DescribeRun(AuditEntry run)
    {
        var time = run.At.ToRelativeText(_clock.GetLocalNow());
        return run.Outcome is AuditOutcome.Failed ? $"{time} · {Strings.OutcomeFailed}" : time;
    }

    private static string Describe(CommandTarget target) => target switch
    {
        CommandTarget.Windows => "Windows (PowerShell)",
        CommandTarget.Root => Strings.LinuxAsRoot,
        _ => "Linux",
    };

    private void Edit(SavedCommand? command, bool isCopy = false)
    {
        var result = _dialogs.ShowForm(new(command is null || isCopy ? Strings.NewCommand : Strings.EditCommand, Strings.Save,
        [
            new(Strings.Name, isCopy ? Strings.CopyOf.With(command!.Name) : command?.Name ?? ""),
            new(Strings.Command, command?.Text ?? ""),
            new(Strings.RunsIn, Describe(command?.Target ?? CommandTarget.Linux), [.. Targets.Select(Describe)]),
            new(Strings.Group, command?.Group ?? Strings.Mine),
            new(Strings.Purpose, command?.Description ?? ""),
        ])
        {
            Validate = Validate,
        });
        if (result is not { Values: [var name, var text, var target, var group, var description] }) return;
        Save(new(name, text, description, group.Length > 0 ? group : Strings.Mine, Targets.First(t => Describe(t) == target), !isCopy && command?.IsFavorite == true), isCopy ? null : command);
    }

    private static string? Validate(FormResult form)
    {
        if (form.Values[0].Length == 0) return Strings.NameRequired;
        return form.Values[1].Length == 0 ? Strings.CommandRequired : null;
    }

    private void Save(SavedCommand command, SavedCommand? previous)
    {
        _commands.Save(command, previous);
        Refresh();
    }

    private void Delete(SavedCommand command)
    {
        if (!_dialogs.Confirm(Strings.DeleteTitle.With(command.Name), Strings.CannotBeUndone, Strings.Delete)) return;
        _commands.Remove(command);
        Refresh();
    }
}
