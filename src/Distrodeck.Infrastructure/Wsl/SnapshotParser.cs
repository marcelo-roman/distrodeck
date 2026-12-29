using System.Text.Json;
using Distrodeck.Application.Errors;
using Distrodeck.Domain.Snapshots;

namespace Distrodeck.Infrastructure.Wsl;

internal static class SnapshotParser
{
    private const string FailurePrefix = "distrodeck:", SkippedPrefix = "skipped\t", PartialLine = "partial";

    public sealed class CopyReader(IProgress<SnapshotProgress> progress)
    {
        private readonly List<string> _skipped = [];
        private long _added;
        private bool _isPartial;

        public SnapshotResult Result => new(_added, _isPartial, [.. _skipped.Distinct()]);

        public void Read(string line)
        {
            if (line == PartialLine)
            {
                _isPartial = true;
                return;
            }

            if (line.StartsWith(SkippedPrefix, StringComparison.Ordinal))
            {
                _skipped.Add(line[SkippedPrefix.Length..]);
                return;
            }

            if (TryParse(line) is { } message) ReadMessage(message);
        }

        private void ReadMessage(JsonElement message)
        {
            switch (Text(message, "message_type"))
            {
                case "status":
                    progress.Report(ReadProgress(message));
                    break;
                case "summary":
                    _added = Number(message, "data_added_packed");
                    break;
            }
        }

        private static SnapshotProgress ReadProgress(JsonElement message)
        {
            var fraction = message.TryGetProperty("percent_done", out var done) ? done.GetDouble() : 0;
            return new(fraction, Number(message, "bytes_done"), Number(message, "total_bytes"));
        }
    }

    public static IReadOnlyList<Snapshot> Snapshots(string output)
    {
        if (string.IsNullOrWhiteSpace(output)) return [];
        using var document = JsonDocument.Parse(output);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return [];
        return [.. document.RootElement.EnumerateArray().Select(ReadSnapshot).OrderByDescending(s => s.CreatedAt)];
    }

    private static Snapshot ReadSnapshot(JsonElement s)
    {
        var (bytes, added) = s.TryGetProperty("summary", out var summary)
            ? (Number(summary, "total_bytes_processed"), Number(summary, "data_added_packed"))
            : (0, 0);
        return new(Text(s, "id"), s.GetProperty("time").GetDateTimeOffset().LocalDateTime, Text(s, "hostname"), s.GetProperty("paths")[0].GetString()!, bytes, added);
    }

    public static IReadOnlyList<SnapshotEntry> Entries(string output, string folder) =>
        [.. output.Split('\n').Select(TryParse).OfType<JsonElement>()
            .Where(e => Text(e, "path") is { Length: > 0 } path && path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal))
            .Select(e => new SnapshotEntry(Text(e, "path"), Text(e, "type") == "dir", Number(e, "size")))
            .OrderByDescending(e => e.IsFolder).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)];

    public static WslException Failure(string error)
    {
        var lines = error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
        {
            if (line.StartsWith(FailurePrefix, StringComparison.Ordinal) && Enum.TryParse<SnapshotFailure>(line[FailurePrefix.Length..], out var failure))
                return new SnapshotException(failure);
        }

        var last = lines.LastOrDefault() ?? error;
        return new(TryParse(last) is { } message && Text(message, "message") is { Length: > 0 } text ? text : last);
    }

    private static JsonElement? TryParse(string line)
    {
        if (!line.StartsWith('{')) return null;
        try
        {
            using var document = JsonDocument.Parse(line);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    private static long Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;
}
