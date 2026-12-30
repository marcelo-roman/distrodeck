using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Terminals;
using Distrodeck.Domain.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Terminals;

public sealed partial class TerminalPanelViewModel(
    ITerminalHost host, ITerminalLooks looks, CommandService commands, DistributionSession session, ISettingsStore settings, IDesktop desktop, IDialogService dialogs,
    IClipboard clipboard, ITextFiles files, Notifier notifier) : ObservableObject
{
    private const int FinishedTabsKept = 8;

    public ObservableCollection<TerminalSession> Sessions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(CanStop), nameof(CanRepeat))]
    public partial TerminalSession? Selected { get; set; }

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial bool IsMaximized { get; set; }

    public IReadOnlyList<ActionViewModel> LogActions =>
    [
        new(Strings.LogSystem, Glyphs.Log, ShowSystemLogCommand),
        new(Strings.LogKernel, Glyphs.Log, ShowKernelLogCommand),
        new(Strings.LogDocker, Glyphs.Log, ShowDockerLogCommand),
    ];

    public bool HasSelection => Selected is not null;
    public bool CanStop => Selected is { IsRunning: true, IsShell: false };
    public bool CanRepeat => Selected is { IsRunning: false, Repeat: not null };

    public bool HasJobs => Sessions.Any(s => s is { IsRunning: true, IsJob: true });

    public double Height
    {
        get => settings.Current.TerminalHeight;
        set
        {
            settings.Current.TerminalHeight = value;
            settings.Save();
        }
    }

    public TerminalSession Run(string title, string distribution, IReadOnlyList<TerminalStep> steps, bool isJob = false)
    {
        var tab = new TerminalSession(host, title, [.. steps.Select(s => commands.BuildCommandLine(s, distribution))]) { Distribution = distribution, Steps = steps, IsShell = steps is [{ Text: "" }], IsJob = isJob };
        ForgetOldTabs();
        Sessions.Add(tab);
        (Selected, IsOpen) = (tab, true);
        tab.PropertyChanged += (_, _) => OnTabChanged(tab);
        tab.Start();
        return tab;
    }

    public TerminalLook FindLook(TerminalSession tab)
    {
        var (look, chosen) = (looks.Find(tab.Distribution), settings.Current);
        return look with
        {
            FontPixels = chosen.TerminalTextSize > 0 ? chosen.TerminalTextSize : look.FontPixels,
            HistoryLines = chosen.TerminalLinesKept > 0 ? chosen.TerminalLinesKept : look.HistoryLines,
        };
    }

    public void ShowLog(string title, string distribution, string command, CommandTarget target = CommandTarget.Root)
    {
        if (Sessions.FirstOrDefault(s => s.Title == title && s.IsRunning) is { } open) (Selected, IsOpen) = (open, true);
        else Run(title, distribution, [new(command, target)]).Repeat = () => ShowLog(title, distribution, command, target);
    }

    [RelayCommand]
    private void OpenShell()
    {
        if (session.RequestSelected() is { } distribution) Run(distribution, distribution, [TerminalStep.Shell]);
    }

    [RelayCommand]
    private void ShowSystemLog() => ShowLogOfSelected(Strings.LogSystem, "journalctl -n 300 -f 2>/dev/null || tail -n 300 -F /var/log/syslog /var/log/messages");

    [RelayCommand]
    private void ShowKernelLog() => ShowLogOfSelected(Strings.LogKernel, "dmesg -w");

    [RelayCommand]
    private void ShowDockerLog() => ShowLogOfSelected(Strings.LogDocker, "journalctl -u docker -n 300 -f 2>/dev/null || tail -n 300 -F /var/log/docker.log");

    [RelayCommand]
    private void StopSelected()
    {
        if (Selected is { } tab && MayStop(tab)) tab.Stop();
    }

    [RelayCommand]
    private void RepeatSelected()
    {
        if (Selected is not { IsRunning: false, Repeat: { } repeat } tab) return;
        repeat();
        Sessions.Remove(tab);
    }

    [RelayCommand]
    private void Close(TerminalSession? tab)
    {
        if (tab is null || !MayStop(tab)) return;
        var index = Sessions.IndexOf(tab);
        tab.Dispose();
        if (!Sessions.Remove(tab)) return;
        if (Selected is null || Selected == tab) Selected = Sessions.ElementAtOrDefault(Math.Min(index, Sessions.Count - 1));
        if (Sessions.Count == 0) (IsOpen, IsMaximized) = (false, false);
    }

    [RelayCommand]
    private void Toggle()
    {
        if (!IsOpen && Sessions.Count == 0) OpenShell();
        else IsOpen = !IsOpen;
    }

    [RelayCommand]
    private void ToggleSize() => IsMaximized = !IsMaximized;

    public void Copy(string text) => clipboard.CopyAndNotify(text, notifier);

    public void OpenLink(string address)
    {
        if (Uri.TryCreate(address, UriKind.Absolute, out var link) && link.Scheme is "http" or "https") _ = notifier.RunAsync(() => desktop.OpenUrl(link.AbsoluteUri));
    }

    public Task SaveLogAsync(string text) => dialogs.PickFileToSave(Strings.LogFilter, Selected is { } tab ? $"{tab.Title}.log" : "") is { } path
        ? notifier.RunAsync(() => files.Save(path, text), Strings.ExportDone.With(path))
        : Task.CompletedTask;

    private bool MayStop(TerminalSession tab) =>
        tab is not { IsRunning: true, IsJob: true } || dialogs.Confirm(Strings.StopJobTitle.With(tab.Title), Strings.StopJobMessage, Strings.Stop);

    private void ShowLogOfSelected(string title, string command)
    {
        if (session.RequestSelected() is { } distribution) ShowLog($"{title} · {distribution}", distribution, command);
    }

    private void OnTabChanged(TerminalSession tab)
    {
        if (tab.IsRunning) return;
        if (tab.IsShell) Close(tab);
        OnPropertyChanged(nameof(CanStop));
        OnPropertyChanged(nameof(CanRepeat));
    }

    private void ForgetOldTabs()
    {
        foreach (var old in Sessions.Where(s => !s.IsRunning).SkipLast(FinishedTabsKept - 1).ToList()) Sessions.Remove(old);
    }
}
