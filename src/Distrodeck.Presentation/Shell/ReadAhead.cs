using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.Presentation.Shell;

// Reads the pages before the user opens them: one at a time, only with the window in use and never while WSL has other work to do.
public sealed class ReadAhead(PageCatalog pages, DistributionSession session, VmWatcher watcher, Notifier notifier)
{
    private bool _isReading;

    public async Task RunAsync()
    {
        if (_isReading || notifier.IsBusy || watcher.IsBusy || session.SelectedName is not { } name || !session.CanRead(name)) return;
        if (pages.All.OfType<IReadAhead>().FirstOrDefault(p => p.IsDue) is not { } page) return;
        _isReading = true;
        await page.ReadAheadAsync();
        _isReading = false;
    }
}
