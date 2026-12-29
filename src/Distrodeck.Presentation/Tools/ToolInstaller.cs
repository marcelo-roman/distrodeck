using Distrodeck.Application.Tools;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Tools;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Tools;

public sealed class ToolInstaller(ToolService tools, ToolJobs jobs, DistributionSession session, IDialogService dialogs)
{
    public ToolJobState? FindJob(string tool) => jobs.Find(KeyOf(session.SelectedName, tool));

    public void Install(ToolStatus tool)
    {
        if (session.RequestSelected() is not { } distribution) return;
        jobs.Add(new ToolJob(KeyOf(distribution, tool.Id), Strings.InstallTitle.With(tool.Name), distribution, tools.BuildInstall(distribution, tool), AuditAction.ToolInstalled, tool.Name, distribution));
    }

    public void Update(ToolStatus tool)
    {
        if (tool.IsMajorJump && !dialogs.Confirm(Strings.MajorUpdateTitle.With(tool.Name, tool.LatestVersion), Strings.MajorUpdateMessage.With(tool.Installed!.Version), Strings.Update)) return;
        if (session.RequestSelected() is { } distribution) jobs.Add(CreateUpdate(distribution, tool));
    }

    public ToolJob CreateUpdate(string distribution, ToolStatus tool) => new(KeyOf(distribution, tool.Id), Strings.UpdateTitle.With(tool.Name), distribution,
        tools.BuildUpdate(distribution, tool), AuditAction.ToolUpdated, tool.Name, $"{distribution}: {tool.Installed!.Version} → {tool.LatestVersion ?? "?"}");

    public void Remove(ToolStatus tool)
    {
        if (!dialogs.Confirm(Strings.RemoveToolTitle.With(tool.Name), Strings.RemoveToolMessage.With(session.SelectedName, tool.Installed!.Path), Strings.Remove)) return;
        if (session.RequestSelected() is not { } distribution) return;
        jobs.Add(new ToolJob(KeyOf(distribution, tool.Id), Strings.RemoveTitle.With(tool.Name), distribution, tools.BuildRemove(tool), AuditAction.ToolRemoved, tool.Name, distribution));
    }

    private static string KeyOf(string? distribution, string tool) => $"{distribution}/{tool}";
}
