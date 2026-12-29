namespace Distrodeck.Application.Updates;

public interface IReleaseFeed
{
    Task<AppRelease?> GetLatestAsync();
}
