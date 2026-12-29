namespace Distrodeck.Application.Updates;

public interface IAppInstaller
{
    bool CanInstall { get; }

    Task<string> DownloadAsync(AppRelease release);

    void Run(string setup);
}
