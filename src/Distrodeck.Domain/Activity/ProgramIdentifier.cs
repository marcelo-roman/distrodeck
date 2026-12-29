namespace Distrodeck.Domain.Activity;

// Many programs run inside an interpreter, so the list of processes shows only "node" or "python". What they are is in the command line.
public static class ProgramIdentifier
{
    private const string Packages = "node_modules/", Commands = ".bin/", LinkedCommands = ".bin/../";

    private static readonly string[] OptionsWithValue = ["-r", "--require", "--import", "--loader", "--env-file", "-C", "--conditions", "-X", "-W", "-cp", "-classpath", "--class-path", "-d", "-c"];

    private static readonly (string Folder, ProgramIdentity Program)[] ByFolder =
    [
        ("/.vscode-server/", new("VS Code Server", "code")),
        ("/.cursor-server/", new("Cursor Server", "code")),
        ("/.windsurf-server/", new("Windsurf Server", "code")),
        ("/JetBrains/", new("JetBrains Gateway", "code")),
    ];

    public static ProgramIdentity Identify(string name, string commandLine)
    {
        var words = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var program = words.Length > 0 ? FileName(words[0]).TrimEnd(':') : name;
        var script = FindScript(program, words);
        if (FindByFolder(words.FirstOrDefault(), script) is { } known) return known;
        return Interpreter(program) switch
        {
            null => KnownPrograms.Find(program) ?? KnownPrograms.Find(name) ?? new(name == "MainThread" ? program : name),
            var interpreter when script is null => KnownPrograms.Find(interpreter) ?? new(interpreter),
            "node" or "bun" or "deno" => IdentifyScript(NameOfPackage(script), "node"),
            "java" => IdentifyScript(script.EndsWith(".jar", StringComparison.Ordinal) ? FileName(script) : script, "java"),
            "dotnet" => IdentifyScript(TrimEnd(FileName(script), ".dll"), "dotnet"),
            var interpreter => IdentifyScript(FileName(script), KnownPrograms.Find(interpreter)?.Family),
        };
    }

    // From "docker.io/library/postgres:16" to PostgreSQL.
    public static ProgramIdentity IdentifyImage(string image)
    {
        var name = FileName(image).Split(':', '@')[0];
        return KnownPrograms.Find(name) ?? new(name);
    }

    private static ProgramIdentity IdentifyScript(string script, string? family) => KnownPrograms.Find(script) ?? new(script, family);

    private static ProgramIdentity? FindByFolder(params ReadOnlySpan<string?> paths)
    {
        foreach (var path in paths)
        {
            foreach (var (folder, program) in ByFolder)
                if (path?.Contains(folder, StringComparison.Ordinal) == true) return program;
        }

        return null;
    }

    private static string? Interpreter(string program) => program switch
    {
        "node" or "nodejs" => "node",
        "bun" or "deno" or "java" or "ruby" or "php" or "dotnet" or "bash" or "zsh" or "sh" => program,
        _ => program.StartsWith("python", StringComparison.Ordinal) ? "python" : null,
    };

    private static string? FindScript(string program, string[] words)
    {
        for (var i = 1; i < words.Length; i++)
        {
            if (words[i] is "-m" or "-jar") return words.ElementAtOrDefault(i + 1);
            if (words[i] == "-c" && program is "bash" or "zsh" or "sh") return null;
            if (OptionsWithValue.Contains(words[i])) i++;
            else if (!words[i].StartsWith('-')) return words[i];
        }

        return null;
    }

    private static string NameOfPackage(string script)
    {
        var start = script.LastIndexOf(Packages, StringComparison.Ordinal);
        if (start < 0) return FileName(script);
        var rest = script[(start + Packages.Length)..];
        if (rest.StartsWith(LinkedCommands, StringComparison.Ordinal)) rest = rest[LinkedCommands.Length..];
        if (rest.StartsWith(Commands, StringComparison.Ordinal)) return FileName(rest);
        var parts = rest.Split('/');
        return parts[0].StartsWith('@') && parts.Length > 1 ? $"{parts[0]}/{parts[1]}" : parts[0];
    }

    private static string FileName(string path) => path[(path.LastIndexOf('/') + 1)..];

    private static string TrimEnd(string text, string ending) => text.EndsWith(ending, StringComparison.Ordinal) ? text[..^ending.Length] : text;
}
