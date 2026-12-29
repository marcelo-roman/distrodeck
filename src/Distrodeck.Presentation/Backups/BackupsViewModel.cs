using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Backups;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Backups;

public sealed class BackupsViewModel : ListPageViewModel
{
    private static readonly string[] KeepChoices = ["1", "2", "3", "5", "10"];

    private readonly BackupService _backups;
    private readonly BackupScheduler _scheduler;
    private readonly DistributionsViewModel _distributions;
    private readonly DistributionSession _session;
    private readonly IDialogService _dialogs;
    private readonly Notifier _notifier;
    private readonly FrequencyChoices _frequencies = new(1, 7, 15, 30);

    public BackupsViewModel(BackupService backups, BackupScheduler scheduler, DistributionsViewModel distributions, DistributionSession session, IDialogService dialogs, Notifier notifier)
    {
        (_backups, _scheduler, _distributions, _session, _dialogs, _notifier) = (backups, scheduler, distributions, session, dialogs, notifier);
        MainAction = Action(Strings.BackupNow, Glyphs.Export, new AsyncRelayCommand(RunNowAsync));
        HeaderActions = [Action(Strings.ScheduleWithEllipsis, Glyphs.Settings, new RelayCommand(() => Configure()))];
        scheduler.Finished += (_, _) => Refresh();
    }

    public override string Title => Strings.Backups;
    public override string Glyph => Glyphs.Backup;
    public override string SearchPrompt => Strings.SearchBackup;

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoBackups, Action: MainAction);

    protected override string DescribePage()
    {
        var plan = _backups.Plan;
        if (!plan.IsEnabled || plan.NextRunAt is not { } nextRun) return Strings.BackupOff;
        return _backups.Due.Count > 0 ? Strings.BackupWaiting : Strings.BackupNext.With(string.Join(", ", plan.Distributions), nextRun, plan.Keep);
    }

    protected override IEnumerable<RowViewModel> BuildRows() => _backups.List().Where(f => Matches(Path.GetFileName(f.Path))).Select(BuildRow);

    private RowViewModel BuildRow(BackupFile f)
    {
        var name = Path.GetFileName(f.Path);
        return new()
        {
            Key = f.Path,
            Name = name,
            Glyph = Glyph,
            Description = f.CreatedAt.ToString("g"),
            Detail = f.Bytes.ToSize(),
            Badge = _backups.IsAutomatic(f) ? Strings.Automatic : null,
            Actions = [Action(Strings.RestoreAsNew, Glyphs.Import, new AsyncRelayCommand(() => _distributions.ImportAsync(f.Path)))],
            MoreActions = [Action(Strings.DeleteWithEllipsis, Glyphs.Delete, new AsyncRelayCommand(() => DeleteAsync(f, name)))],
        };
    }

    private async Task RunNowAsync()
    {
        if ((_backups.Plan.Folder.Length == 0 || _backups.Plan.Distributions.Count == 0) && !Configure()) return;
        var running = _backups.Plan.Distributions.Where(_session.IsRunning).ToList();
        if (running.Count > 0 && !_dialogs.Confirm(Strings.StopTitle.With(string.Join(", ", running)), Strings.StopForOperation, Strings.StopAndContinue)) return;
        await _scheduler.RunNowAsync();
    }

    private bool Configure()
    {
        if (_session.SelectableNames.Count == 0)
        {
            _notifier.Show(Strings.NoDistributions, NotificationKind.Error);
            return false;
        }

        if (AskSchedule() is not { } form) return false;
        _backups.Configure(plan => Fill(plan, form));
        Refresh();
        return true;
    }

    private FormResult? AskSchedule()
    {
        var plan = _backups.Plan;
        var names = _session.SelectableNames;
        return _dialogs.ShowForm(new(Strings.ScheduleBackup, Strings.Save,
        [
            new(Strings.BackupFolder, plan.Folder) { Browse = () => _dialogs.PickFolder(Strings.BackupFolder) },
            .. names.Select(n => FormField.Switch(n, plan.Distributions.Contains(n) || names.Count == 1)),
            new(Strings.Frequency, _frequencies.LabelOf(plan.EveryDays), _frequencies.Labels),
            new(Strings.CopiesToKeep, $"{plan.Keep}", KeepChoices),
        ])
        {
            Toggle = (Strings.BackupAutomatically, plan.IsEnabled || plan.Folder.Length == 0),
            Validate = Check,
        });
    }

    private string? Check(FormResult form)
    {
        if (form.Values[0].Length == 0) return Strings.FolderRequired;
        return ReadChosen(form).Count > 0 ? null : Strings.BackupChooseDistribution;
    }

    private void Fill(BackupPlan plan, FormResult form)
    {
        (plan.Distributions, plan.Folder, plan.IsEnabled) = (ReadChosen(form), form.Values[0], form.Toggle);
        (plan.EveryDays, plan.Keep) = (_frequencies.DaysOf(form.Values[^2]), int.Parse(form.Values[^1]));
    }

    private List<string> ReadChosen(FormResult form) => [.. _session.SelectableNames.Where((_, i) => FormField.ReadSwitch(form.Values[i + 1]))];

    private async Task DeleteAsync(BackupFile file, string name)
    {
        if (!_dialogs.Confirm(Strings.DeleteTitle.With(name), Strings.CannotBeUndone, Strings.Delete)) return;
        await _notifier.RunAsync(() => _backups.Delete(file), Strings.DeleteDone.With(name));
        Refresh();
    }
}
