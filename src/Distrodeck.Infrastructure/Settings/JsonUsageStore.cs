using System.Text.Json;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Infrastructure.Settings;

internal sealed class JsonUsageStore(string folder) : IUsageStore
{
    private readonly string _file = Path.Combine(folder, "usage.json");

    public JsonUsageStore() : this(AppPaths.Data) { }

    public IReadOnlyList<DailyUsage> Load()
    {
        try
        {
            return File.Exists(_file) ? JsonSerializer.Deserialize<List<DailyUsage>>(File.ReadAllText(_file), JsonFile.Options) ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public void Save(IReadOnlyList<DailyUsage> days) => JsonFile.Write(_file, days);
}
