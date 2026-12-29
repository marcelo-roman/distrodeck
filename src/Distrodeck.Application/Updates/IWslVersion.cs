namespace Distrodeck.Application.Updates;

public interface IWslVersion
{
    Task<string?> GetInstalledAsync();
}
