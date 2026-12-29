using Distrodeck.Application.Errors;

namespace Distrodeck.Application.Maintenance;

public interface IVirtualDisk
{
    Task WaitUntilReleasedAsync(string path);

    Task CompactAsync(string path);
}
