namespace Distrodeck.Application.Settings;

public interface ISecretStore
{
    string? Get(string name);
    void Set(string name, string value);
}
