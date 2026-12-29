using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslProbe(WslProgram program) : IWslProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // The service may answer while a distribution does not, so one that is on is asked as well.
    public async Task<bool> AnswersAsync(string? distribution)
    {
        try
        {
            var running = await FindRunningAsync(distribution);
            if (running is not null) await program.RunAsync(["-d", running, "--exec", "true"], Timeout);
            return true;
        }
        catch (WslTimeoutException)
        {
            return false;
        }
    }

    private async Task<string?> FindRunningAsync(string? preferred)
    {
        var list = await program.RunAsync(WslArguments.ListRunning, Timeout);
        if (list.ExitCode != 0) return null; // wsl.exe fails when nothing is running
        var names = OutputParser.Names(list.Output);
        return preferred is not null && names.Contains(preferred) ? preferred : names.FirstOrDefault();
    }
}
