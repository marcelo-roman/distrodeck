using Distrodeck.Application.Sessions;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Sessions;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Sessions;

public sealed class SessionForm(IContainerGateway containers, VmWatcher watcher, IDialogService dialogs, ISettingsStore settings, Notifier notifier)
{
    public async Task<WorkSession?> AskAsync(SessionPlace place, WorkSession? current)
    {
        ContainerReading reading = new([], HasAnswered: false);
        await notifier.RunAsync(
            async () => reading = await ContainerReading.ReadAsync(containers, place.Distribution, watcher.Current.ContainerMemoryBytes > 0), Strings.Reading);

        IReadOnlyList<ContainerReference> chosen = current?.Containers ?? [];
        // The chosen ones come first and stay in the list when they no longer exist, so that they can be turned off.
        IReadOnlyList<ContainerReference> choices = [.. chosen, .. reading.Containers.Select(c => new ContainerReference(c.Name, c.Engine)).Except(chosen)];
        var form = dialogs.ShowForm(new(Strings.SessionTitle.With(place.Name), Strings.Save,
        [
            .. choices.Select(c => FormField.Switch(DescribeContainer(c), chosen.Contains(c))),
            new(Strings.SessionCommands, string.Join('\n', current?.Commands ?? [])) { IsMultiline = true },
            FormField.Switch(Strings.OpenInEditor.With(ProgramNames.Describe(settings.Current.Editor)), current?.OpensEditor ?? true),
        ])
        {
            Message = DescribeForm(place, reading.HasAnswered),
            Validate = r => Read(r, choices).HasSteps() ? null : Strings.SessionEmpty,
        });
        return form is null ? null : Read(form, choices);
    }

    private static WorkSession Read(FormResult form, IReadOnlyList<ContainerReference> choices) => new(
        [.. choices.Where((_, i) => FormField.ReadSwitch(form.Values[i]))], WorkSession.ReadCommands(form.Values[^2]), FormField.ReadSwitch(form.Values[^1]));

    private static string DescribeContainer(ContainerReference container)
    {
        var name = Strings.ContainerName.With(container.Name);
        return ProgramNames.Describe(container.Engine) is { } engine ? $"{name} ({engine})" : name;
    }

    private string DescribeForm(SessionPlace place, bool hasEngine)
    {
        var text = Strings.SessionMessage;
        if (!settings.Current.RunsCommandsInside) text += " " + Strings.SessionOutsideMessage;
        return hasEngine ? text : $"{text}\n{Strings.DockerUnavailable.With(place.Distribution)}.";
    }
}
