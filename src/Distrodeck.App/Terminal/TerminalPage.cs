using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace Distrodeck.App.Terminal;

internal static class TerminalPage
{
    private static readonly string[] Styles = ["lib.xterm.css", "terminal.css"];
    private static readonly string[] Scripts = ["lib.xterm.js", "lib.addon-fit.js", "lib.addon-search.js", "lib.addon-web-links.js", "lib.addon-webgl.js", "terminal.js"];

    public static string Build() => Read("terminal.html")
        .Replace("{nonce}", RandomNumberGenerator.GetHexString(32))
        .Replace("{styles}", Join(Styles))
        .Replace("{scripts}", Join(Scripts));

    private static string Join(string[] names) => string.Join('\n', names.Select(Read));

    private static string Read(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Distrodeck.App.Terminal.{name}")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
