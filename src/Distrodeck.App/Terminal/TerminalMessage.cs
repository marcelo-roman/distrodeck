using System.Text.Json;

namespace Distrodeck.App.Terminal;

internal sealed record TerminalMessage(string Type, string Id = "", string Text = "", int Cols = 0, int Rows = 0)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static TerminalMessage? Read(string json) => JsonSerializer.Deserialize<TerminalMessage>(json, Options);

    public static string Write(object message) => JsonSerializer.Serialize(message, Options);
}
