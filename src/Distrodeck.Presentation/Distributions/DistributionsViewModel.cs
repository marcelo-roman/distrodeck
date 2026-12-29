using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Domain.Distributions;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.Presentation.Distributions;

public sealed class DistributionsViewModel : ListPageViewModel
{
    private const int LargestDisk = 64 * 1024; // the limit of the VHDX format, in GB

    private readonly DistributionService _distributions;
    private readonly DistributionSession _session;
    private readonly TemplateService _templates;
    private readonly DistributionOptions _options;
    private readonly IDesktop _desktop;
    private readonly IDialogService _dialogs;
    private readonly TerminalPanelViewModel _panel;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;

    public DistributionsViewModel(
        DistributionService distributions, TemplateService templates, DistributionOptions options, DistributionSession session, IDesktop desktop, IDialogService dialogs, TerminalPanelViewModel panel, Notifier notifier, TimeProvider clock)
    {
        (_distributions, _templates, _options, _session, _desktop, _dialogs, _panel, _notifier, _clock) = (distributions, templates, options, session, desktop, dialogs, panel, notifier, clock);
        MainAction = Action(Strings.NewDistribution, Glyphs.Add, new AsyncRelayCommand(CreateAsync));
        HeaderActions = [Action(Strings.ImportBackup, Glyphs.Import, new AsyncRelayCommand(() => ImportAsync()))];
    }

    public override string Title => Strings.Distributions;
    public override string Glyph => Glyphs.Distribution;
    public override bool StartsSection => true;
    public override string SearchPrompt => Strings.SearchDistribution;

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoDistributions, Action: MainAction) { Logo = Logo.Linux };

    protected override string DescribePage() =>
        Strings.DistributionsSubtitle.With(_session.All.Count, _session.All.Count(d => d.IsRunning), _session.All.Sum(d => d.DiskBytes).ToGigabytes());

    protected override IEnumerable<RowViewModel> BuildRows() =>
        _session.All.Where(d => Matches(d.Name, d.OperatingSystem, _options.NoteOf(d))).Select(BuildRow);

    private RowViewModel BuildRow(Distribution d)
    {
        var openTerminal = Action(Strings.OpenTerminal, Glyphs.Terminal, new AsyncRelayCommand(() => _notifier.RunAsync(() => _desktop.OpenTerminal(d.Name))));
        var stop = Action(Strings.Stop, Glyphs.Stop, new AsyncRelayCommand(() => StopAsync(d)));
        return new()
        {
            Key = d.Name,
            Name = d.Name,
            Glyph = Glyph,
            Logo = DistributionLogos.Of(d),
            Image = d.IconPath,
            Description = string.Join(" · ", new[] { _options.NoteOf(d), d.OperatingSystem, $"WSL {d.WslVersion}", d.DiskBytes.ToGigabytes(), d.ManagedBy is { } owner ? Strings.ManagedBy.With(owner) : "" }.Where(t => t.Length > 0)),
            Badge = d.IsDefault ? Strings.Default : null,
            IsActive = d.IsRunning,
            Status = d.IsRunning ? Strings.Running : Strings.Stopped,
            PrimaryCommand = d.CanModify ? openTerminal.Command : null,
            Actions = [.. d.CanModify ? [openTerminal] : Array.Empty<ActionViewModel>(), .. d.IsRunning ? [stop] : Array.Empty<ActionViewModel>()],
            MoreActions = d.CanModify ? BuildMenu(d) : [],
        };
    }

    private List<ActionViewModel> BuildMenu(Distribution d)
    {
        List<ActionViewModel> menu =
        [
            Action(Strings.OpenFiles, Glyphs.OpenFolder, new AsyncRelayCommand(() => _notifier.RunAsync(() => _desktop.OpenFolder(d.Name, "/")))),
            Action(Strings.CloneWithEllipsis, Glyphs.Copy, new AsyncRelayCommand(() => CloneAsync(d))),
            Action(Strings.ExportBackup, Glyphs.Export, new AsyncRelayCommand(() => ExportAsync(d))),
            Action(Strings.MoveDisk, Glyphs.Move, new AsyncRelayCommand(() => MoveAsync(d))),
            Action(Strings.GrowDiskWithEllipsis, Glyphs.Disk, new AsyncRelayCommand(() => GrowDiskAsync(d))),
            .. _options.BuildActions(d, Refresh),
            Action(Strings.SaveTemplate, Glyphs.Save, new AsyncRelayCommand(() => SaveTemplateAsync(d))),
            Action(Strings.ApplyTemplate, Glyphs.Template, new AsyncRelayCommand(() => ApplyTemplateAsync(d))),
            Action(Strings.DeleteWithEllipsis, Glyphs.Delete, new AsyncRelayCommand(() => DeleteAsync(d))),
        ];
        if (!d.IsDefault) menu.Insert(1, Action(Strings.MakeDefault, Glyphs.Pin, new AsyncRelayCommand(() => MakeDefaultAsync(d))));
        if (d.IsRunning) menu.Insert(0, Action(Strings.Restart, Glyphs.Refresh, new AsyncRelayCommand(() => _session.RestartAsync(d))));
        return menu;
    }

    private async Task StopAsync(Distribution d)
    {
        if (!_dialogs.Confirm(Strings.StopTitle.With(d.Name), Strings.StopMessage, Strings.Stop)) return;
        await _notifier.RunAsync(() => _distributions.StopAsync(d), Strings.Stopping.With(d.Name), Strings.StoppedDone.With(d.Name));
        await _session.RefreshAsync();
    }

    private async Task CloneAsync(Distribution d)
    {
        var result = _dialogs.ShowForm(new(Strings.CloneTitle.With(d.Name), Strings.Clone, [new(Strings.Name, $"{d.Name}-clone")])
        {
            Message = d.IsRunning ? Strings.StopMessage : null,
            Validate = r => ValidateNewName(r.Values[0]),
        });
        if (result is not { Values: [var name] }) return;
        await _notifier.RunOperationAsync(() => _distributions.CloneAsync(d, name), Strings.Cloning.With(d.Name), Strings.CreateDone.With(name));
        await _session.RefreshAsync();
    }

    private async Task MakeDefaultAsync(Distribution d)
    {
        await _notifier.RunAsync(() => _distributions.SetDefaultAsync(d), done: Strings.DefaultDone.With(d.Name));
        await _session.RefreshAsync();
    }

    private async Task ExportAsync(Distribution d)
    {
        if (_dialogs.PickFileToSave(Strings.BackupFilter, $"{d.Name}-{_clock.GetLocalNow():yyyy-MM-dd}") is not { } file) return;
        if (!(DistributionService.ExportNeedsShutdown(file) ? ConfirmShutdown() : ConfirmStop(d))) return;
        await _notifier.RunOperationAsync(() => _distributions.ExportAsync(d, file), Strings.Exporting.With(d.Name), Strings.ExportDone.With(file));
        await _session.RefreshAsync();
    }

    private async Task MoveAsync(Distribution d)
    {
        if (_dialogs.PickFolder(Strings.MoveDisk) is not { } folder || !ConfirmShutdown()) return;
        await _notifier.RunOperationAsync(() => _distributions.MoveAsync(d, folder), Strings.Moving.With(d.Name), Strings.MoveDone.With(d.Name, folder));
        await _session.RefreshAsync();
    }

    private async Task GrowDiskAsync(Distribution d)
    {
        if (!ConfirmStart(d)) return;
        var current = 0;
        if (!await _notifier.RunAsync(async () => current = (int)(await _distributions.GetDiskCapacityAsync(d) >> 30), Strings.Reading)) return;
        await _session.RefreshAsync();
        var result = _dialogs.ShowForm(new(Strings.GrowDiskTitle.With(d.Name), Strings.GrowDisk, [new(Strings.NewDiskLimit, $"{current * 2L}")])
        {
            Message = Strings.GrowDiskMessage.With(current),
            Validate = r => IsLargerDisk(r.Values[0], current) ? null : Strings.DiskLimitOutOfRange.With(current, LargestDisk),
        });
        if (result is not { Values: [var size] } || !ConfirmShutdown()) return;
        await _notifier.RunOperationAsync(() => _distributions.GrowDiskAsync(d, int.Parse(size)), Strings.GrowingDisk.With(d.Name), Strings.GrowDiskDone.With(d.Name, size));
        await _session.RefreshAsync();
    }

    private static bool IsLargerDisk(string text, int current) => int.TryParse(text, out var size) && size > current && size <= LargestDisk;

    private bool ConfirmStop(Distribution d) => !d.IsRunning || _dialogs.Confirm(Strings.StopTitle.With(d.Name), Strings.StopForOperation, Strings.StopAndContinue);

    private bool ConfirmShutdown() =>
        !_session.All.Any(d => d.IsRunning) || _dialogs.Confirm(Strings.ShutdownTitle, Strings.ShutdownForOperation, Strings.ShutdownAndContinue);

    private async Task DeleteAsync(Distribution d)
    {
        var form = new FormRequest(Strings.DeleteTitle.With(d.Name), Strings.Delete, [new(Strings.TypeNameToConfirm.With(d.Name))])
        {
            Message = Strings.DeleteDistributionMessage.With(d.DiskBytes.ToGigabytes()),
            Validate = r => r.Values[0] == d.Name ? null : Strings.NameDoesNotMatch,
        };
        if (_dialogs.ShowForm(form) is null) return;
        await _notifier.RunOperationAsync(() => _distributions.DeleteAsync(d), Strings.Deleting.With(d.Name), Strings.DeleteDone.With(d.Name));
        await _session.RefreshAsync();
    }

    private async Task CreateAsync()
    {
        IReadOnlyList<OnlineDistribution> catalog = [];
        if (!await _notifier.RunAsync(async () => catalog = await _distributions.GetOnlineCatalogAsync(), Strings.LoadingCatalog)) return;
        var titles = catalog.Select(o => o.DisplayName).ToList();
        if (titles.Count == 0)
        {
            _notifier.Show(Strings.CatalogEmpty, NotificationKind.Error);
            return;
        }

        var result = _dialogs.ShowForm(new(Strings.NewDistribution, Strings.Create,
        [
            new(Strings.Distribution, titles[0], titles) { Logos = [.. titles.Select(DistributionLogos.Of)] }, new(Strings.Name), new(Strings.User), new(Strings.Password) { IsSecret = true },
        ])
        {
            Validate = ValidateNew,
        });
        if (result is not { Values: [var title, var name, var user, var password] }) return;
        var distribution = new NewDistribution(catalog[titles.IndexOf(title)].Id, name, user, password);
        await _notifier.RunOperationAsync(() => _distributions.CreateAsync(distribution), Strings.Creating.With(name), Strings.CreateDone.With(name));
        await _session.RefreshAsync();
    }

    private string? ValidateNew(FormResult form)
    {
        if (ValidateNewName(form.Values[1]) is { } problem) return problem;
        if (!NewDistribution.IsValidUser(form.Values[2])) return Strings.UserInvalidName;
        return form.Values[3].Length == 0 ? Strings.PasswordRequired : null;
    }

    private async Task SaveTemplateAsync(Distribution d)
    {
        if (_dialogs.PickFileToSave(Strings.TemplateFilter, d.Name) is not { } file || !ConfirmStart(d)) return;
        await _notifier.RunAsync(() => _templates.SaveAsync(d.Name, file), Strings.SavingTemplate, Strings.SaveTemplateDone.With(file));
    }

    private async Task ApplyTemplateAsync(Distribution d)
    {
        if (_dialogs.PickFileToOpen(Strings.TemplateFilter) is not { } file) return;
        await _notifier.RunAsync(async () =>
        {
            var template = _templates.Load(file);
            var message = Strings.ApplyTemplateMessage.With(template.Aliases.Count, template.Packages.Count);
            if (!_dialogs.Confirm(Strings.ApplyTemplateTitle.With(d.Name), message, Strings.Apply)) return;
            if (await _templates.ApplyAsync(d.Name, template) is { } packages) _panel.Run(Strings.InstallingPackages, d.Name, [packages], isJob: true);
            _notifier.Show(Strings.ApplyTemplateDone);
        });
        await _session.RefreshAsync();
    }

    private bool ConfirmStart(Distribution d) => d.IsRunning || _dialogs.Confirm(Strings.StartTitle.With(d.Name), Strings.StartMessage, Strings.Start);

    public async Task ImportAsync(string? file = null)
    {
        file ??= _dialogs.PickFileToOpen(Strings.ImportFilter);
        if (file is null) return;
        var isDisk = BackupFormat.FromPath(file) == BackupFormat.VirtualDisk;
        var result = _dialogs.ShowForm(new(Strings.ImportBackup, Strings.Import, [new(Strings.Name)])
        {
            Message = Strings.ImportMessage.With(Path.GetFileName(file)),
            Toggle = isDisk ? (Strings.ImportInPlace, false) : null,
            Validate = r => ValidateNewName(r.Values[0]),
        });
        if (result is null) return;
        var name = result.Values[0];
        await _notifier.RunOperationAsync(() => _distributions.ImportAsync(name, file, inPlace: isDisk && result.Toggle), Strings.Importing.With(name), Strings.ImportDone.With(name));
        await _session.RefreshAsync();
    }

    private string? ValidateNewName(string name) => ErrorDescriber.Describe(Distribution.ValidateName(name, _session.All.Select(d => d.Name)));
}
