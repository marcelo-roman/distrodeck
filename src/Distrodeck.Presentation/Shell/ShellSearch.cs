using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Commands;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Terminals;
using Distrodeck.Presentation.VirtualMachine;

namespace Distrodeck.Presentation.Shell;

public sealed class ShellSearch(
    CommandService commands, CommandRunner runner, ProfileService profiles, ProfileSwitcher switcher, DistributionSession session, PageCatalog pages, TerminalPanelViewModel terminal)
{
    private const int MaximumResults = 50;

    public IReadOnlyList<RowViewModel> Find(string query, Action<PageViewModel> openPage) =>
    [
        .. FindActions().Concat(FindCommands()).Concat(FindPages(openPage)).Concat(FindProfiles()).Concat(FindProjects())
            .Where(r => Formatting.Matches(query, r.Name, r.Key, r.Detail))
            .OrderByDescending(r => r.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
            .Take(MaximumResults),
    ];

    private IEnumerable<RowViewModel> FindActions() =>

    [
        Result(Strings.NewTerminalHere, Glyphs.Terminal, Strings.KindAction, terminal.OpenShellCommand),
        Result(Strings.OpenTerminal, Glyphs.Terminal, Strings.KindAction, pages.Home.OpenTerminalCommand),
        Result(Strings.LogSystem, Glyphs.Log, Strings.KindLog, terminal.ShowSystemLogCommand),
        Result(Strings.LogKernel, Glyphs.Log, Strings.KindLog, terminal.ShowKernelLogCommand),
        Result(Strings.LogDocker, Glyphs.Log, Strings.KindLog, terminal.ShowDockerLogCommand),
    ];

    private IEnumerable<RowViewModel> FindCommands() => commands.Commands
        .OrderByDescending(c => c.IsFavorite)
        .Select(c => Result(c.Name, Glyphs.Play, Strings.KindCommand, new AsyncRelayCommand(() => runner.RunAsync(c)), c.Text));

    private IEnumerable<RowViewModel> FindPages(Action<PageViewModel> openPage) => pages.All
        .Select(p => Result(p.Title, p.Glyph, Strings.KindPage, new RelayCommand(() => openPage(p))));

    private IEnumerable<RowViewModel> FindProfiles() => profiles.Profiles
        .Select(p => Result(Strings.UseProfile.With(p.Name), Glyphs.Profile, Strings.KindAction, new AsyncRelayCommand(() => switcher.ApplyAsync(p))));

    private IEnumerable<RowViewModel> FindProjects() => session.Workspace.Projects
        .Select(p => Result(p.Name, Glyphs.Folder, p.Group.Length > 0 ? p.Group : Strings.KindProject, new AsyncRelayCommand(() => pages.Projects.OpenInEditorAsync(p)), p.Path));

    private static RowViewModel Result(string name, string glyph, string kind, ICommand command, string? searchable = null) =>
        new() { Key = searchable ?? name, Name = name, Glyph = glyph, Detail = kind, PrimaryCommand = command };
}
