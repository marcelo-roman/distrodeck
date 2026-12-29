using Distrodeck.Domain.Tools;

namespace Distrodeck.Application.Tools;

public interface IToolGateway
{
    Task<IReadOnlyList<PackageUpdate>> GetPackageUpdatesAsync(string distribution);

    string BuildPreparation(string tool, string home);

    string BuildInstallation(string tool, string folder);
    string BuildRemoval(string tool, string path);

    string BuildPackageUpdate(IReadOnlyList<string> packages);
}
