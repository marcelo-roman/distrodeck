using Distrodeck.Application.Distributions;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Distributions;

public sealed class DistributionStarter(DistributionService distributions, ISettingsStore settings, Notifier notifier) : IBackgroundJob
{
    private bool _hasRun;

    public async Task OnSampledAsync()
    {
        if (_hasRun) return;
        _hasRun = true;
        var chosen = settings.Current.Preferences.Where(p => p.Value.StartsWithApp).Select(p => p.Key).ToHashSet();
        if (chosen.Count > 0) await notifier.RunOperationAsync(() => StartAsync(chosen), Strings.Starting.With(string.Join(", ", chosen)));
    }

    private async Task StartAsync(HashSet<string> chosen)
    {
        foreach (var distribution in (await distributions.GetAllAsync(isVmRunning: false)).Where(d => chosen.Contains(d.Name)))
            await notifier.RunAsync(() => distributions.StartAsync(distribution), done: Strings.StartedDone.With(distribution.Name));
    }
}
