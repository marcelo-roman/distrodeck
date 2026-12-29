using Distrodeck.Application.Errors;
using Distrodeck.Application.Updates;
using Distrodeck.Infrastructure.Updates;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslVersionReader(WslCli cli) : IWslVersion
{
    public async Task<string?> GetInstalledAsync()
    {
        try
        {
            return WebVersionFeed.FindVersion(OutputParser.Lines(await cli.ReadAsync(["--version"])).FirstOrDefault() ?? "");
        }
        catch (WslException)
        {
            return null;
        }
    }
}
