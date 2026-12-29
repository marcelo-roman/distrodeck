using System.Runtime.Versioning;
using Distrodeck.Application.Settings;

namespace Distrodeck.Infrastructure.Machine;

// What a package writes in the registry is private to it, so Windows would never see the value of RegistryStartup.
[SupportedOSPlatform("windows")]
internal sealed class PackageStartup : IStartupRegistration
{
    public bool IsEnabled
    {
        get => Run(task => task.State is StartupTask.TaskState.Enabled or StartupTask.TaskState.EnabledByPolicy);
        set => Run(task =>
        {
            if (value) task.Enable();
            else task.Disable();
            return value;
        });
    }

    // Away from the thread of the window, which could not wait for the answer.
    private static bool Run(Func<StartupTask, bool> action) => Task.Run(() =>
    {
        using var task = StartupTask.Open(PackageIdentity.StartupTaskId);
        return action(task);
    }).GetAwaiter().GetResult();
}
