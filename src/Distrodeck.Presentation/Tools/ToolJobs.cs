using Distrodeck.Application.Audit;
using Distrodeck.Application.Workspaces;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.Presentation.Tools;

public sealed class ToolJobs(TerminalPanelViewModel panel, WorkspaceService workspaces, AuditTrail audit, Notifier notifier)
{
    private readonly List<(ToolJob Job, ToolJobState State)> _jobs = [];

    public event EventHandler? Changed;

    public event EventHandler? Finished;

    public bool IsBusy => _jobs.Count > 0;

    public ToolJobState? Find(string key) => _jobs.Where(j => j.Job.Key == key).Select(j => (ToolJobState?)j.State).FirstOrDefault();

    public void Add(params IEnumerable<ToolJob> jobs)
    {
        var wasBusy = IsBusy;
        _jobs.AddRange(jobs.Where(j => Find(j.Key) is null or ToolJobState.Done).Select(j => (j, ToolJobState.Waiting)));
        Changed?.Invoke(this, EventArgs.Empty);
        if (!wasBusy && IsBusy) _ = RunAllAsync();
    }

    private async Task RunAllAsync()
    {
        while (_jobs.FindIndex(j => j.State is ToolJobState.Waiting) is >= 0 and var index)
        {
            var job = _jobs[index].Job;
            Mark(index, ToolJobState.Running);
            await RunAsync(job);
            Mark(index, ToolJobState.Done);
        }

        foreach (var distribution in _jobs.Select(j => j.Job.Distribution).Where(d => d.Length > 0).Distinct().ToList())
            await notifier.RunAsync(() => workspaces.RefreshToolsAsync(distribution));
        _jobs.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
        Finished?.Invoke(this, EventArgs.Empty);
    }

    private async Task RunAsync(ToolJob job)
    {
        var pending = audit.Begin(job.Action, job.Target, job.Detail);
        var tab = panel.Run(job.Title, job.Distribution, job.Steps, isJob: true);
        var state = await tab.Completion;
        pending.End(state.ToOutcome(), state is TerminalState.Failed ? tab.StateText : "");
        if (state is TerminalState.Failed) notifier.Show(Strings.JobFailed.With(job.Title), NotificationKind.Error);
        if (state is TerminalState.Succeeded) notifier.Show(Strings.JobDone.With(job.Title));
    }

    private void Mark(int index, ToolJobState state)
    {
        _jobs[index] = (_jobs[index].Job, state);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
