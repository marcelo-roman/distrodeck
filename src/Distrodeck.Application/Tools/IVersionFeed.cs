using Distrodeck.Domain.Tools;

namespace Distrodeck.Application.Tools;

public interface IVersionFeed
{
    Task<string?> GetLatestAsync(VersionSource source);
}
