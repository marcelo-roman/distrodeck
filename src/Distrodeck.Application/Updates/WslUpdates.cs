using Distrodeck.Application.Tools;
using Distrodeck.Domain.Tools;

namespace Distrodeck.Application.Updates;

public sealed class WslUpdates(IWslVersion wsl, IVersionFeed feed)
{
    private static readonly VersionSource Source = VersionSource.GitHub("microsoft/WSL");

    public string? Installed { get; private set; }
    public string? Latest { get; private set; }

    public bool HasUpdate => Installed is not null && Latest is not null && ToolVersion.IsNewer(Latest, Installed);

    public async Task RefreshAsync()
    {
        var (installed, latest) = (wsl.GetInstalledAsync(), feed.GetLatestAsync(Source));
        Installed = await installed;
        Latest = await latest ?? Latest;
    }
}
