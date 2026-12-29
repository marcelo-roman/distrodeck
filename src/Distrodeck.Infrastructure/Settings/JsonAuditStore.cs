using System.Text.Json;
using Distrodeck.Application.Audit;
using Distrodeck.Domain.Audit;

namespace Distrodeck.Infrastructure.Settings;

internal sealed class JsonAuditStore(string folder) : IAuditStore
{
    private static readonly JsonSerializerOptions OneLine = new(JsonFile.Options) { WriteIndented = false };

    private readonly string _file = Path.Combine(folder, "audit.jsonl");

    public JsonAuditStore() : this(AppPaths.Data) { }

    public IReadOnlyList<AuditEntry> Load() => File.Exists(_file) ? [.. File.ReadLines(_file).Select(Read).OfType<AuditEntry>()] : [];

    public void Append(AuditEntry entry)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.AppendAllText(_file, Write(entry) + "\n");
        }
        catch (IOException)
        {
            // The action already happened: failing here would report it as failed.
        }
    }

    public void Replace(IReadOnlyList<AuditEntry> entries)
    {
        Directory.CreateDirectory(folder);
        var temporary = _file + ".new";
        File.WriteAllLines(temporary, entries.Select(Write));
        File.Move(temporary, _file, overwrite: true);
    }

    private static string Write(AuditEntry entry) => JsonSerializer.Serialize(entry, OneLine);

    private static AuditEntry? Read(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<AuditEntry>(line, OneLine);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
