namespace Distrodeck.Infrastructure.Settings;

// The first time the package opens, it takes a copy of the data of the installed app, which keeps its own.
internal static class DataImport
{
    public static void Run(string source, string destination)
    {
        if (Directory.Exists(destination) || !Directory.Exists(source)) return;
        var partial = destination + ".new";
        if (Directory.Exists(partial)) Directory.Delete(partial, recursive: true);
        Directory.CreateDirectory(partial);
        foreach (var file in Directory.EnumerateFiles(source)) File.Copy(file, Path.Combine(partial, Path.GetFileName(file)));
        Directory.Move(partial, destination); // all or nothing: half of the data would never be completed
    }
}
