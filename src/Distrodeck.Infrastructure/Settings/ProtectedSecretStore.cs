using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Distrodeck.Application.Settings;

namespace Distrodeck.Infrastructure.Settings;

[SupportedOSPlatform("windows")]
internal sealed class ProtectedSecretStore(string folder) : ISecretStore
{
    private readonly string _file = Path.Combine(folder, "secrets.json");

    public ProtectedSecretStore() : this(AppPaths.Data) { }

    public string? Get(string name)
    {
        try
        {
            return Load().TryGetValue(name, out var value)
                ? Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser))
                : null;
        }
        catch (Exception e) when (e is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }

    public void Set(string name, string value)
    {
        Dictionary<string, string> secrets;
        try
        {
            secrets = Load();
        }
        catch (JsonException)
        {
            secrets = [];
        }

        secrets[name] = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
        JsonFile.Write(_file, secrets);
    }

    private Dictionary<string, string> Load() =>
        File.Exists(_file) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_file), JsonFile.Options) ?? [] : [];
}
