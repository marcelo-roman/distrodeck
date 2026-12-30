using System.Text;
using Distrodeck.Domain.Maintenance;
using Distrodeck.Domain.Snapshots;
using Distrodeck.Infrastructure.Localization;

namespace Distrodeck.Infrastructure.Wsl;

internal static class ShellScripts
{
    public static string WindowsDrives { get; } = Load("windows-drives.sh");
    public static string ReadTools { get; } = WindowsDrives + WithShellDetection("read-tools.sh");
    public static string ReadPackageUpdates => LoadMessages() + Load("package-manager.sh") + Load("read-package-updates.sh");
    public static string UpdatePackages(IReadOnlyList<string> packages) => $"PACKAGES='{string.Join(' ', packages)}'\n" + LoadMessages() + Load("package-manager.sh") + Load("update-packages.sh");
    public static string PrepareTool(string tool, string home) => WithTool(tool, "OWNER_HOME", home) + Load("prepare-tool.sh");
    public static string InstallTool(string tool, string folder) => WithTool(tool, "DIR", folder) + Load("detect-shell.sh") + Load("install-tool.sh");
    public static string RemoveTool(string tool, string path) => WithTool(tool, "TOOL_PATH", path) + Load("remove-tool.sh");
    public static string ReadProjects(string folder) => WithProjectsFolder(folder, "read-projects.sh");
    public static string ReadAliasFile { get; } = WithShellDetection("read-alias-file.sh");
    public static string ListAliases { get; } = WithShellDetection("list-aliases.sh");
    public static string InstallRunner { get; } = $"DETECT_SHELL='{ToBase64(Load("detect-shell.sh"))}'\n" + Load("install-runner.sh");
    public static string RunCommand(string command) => $"COMMAND='{ToBase64(command)}'\n" + WithShellDetection("run-command.sh");

    public static string ReadActivity { get; } = Load("container-engines.sh") + Load("read-activity.sh");
    public static string ReadLoad { get; } = Load("read-load.sh");
    public static string ReadPorts => LoadMessages() + Load("read-ports.sh");
    public static string ReadCleanup(string projectsFolder) => $"IDLE_DAYS={CleanupItem.IdleProjectDays}\n" + WithProjectsFolder(projectsFolder, "read-cleanup.sh");
    public static string ReadHealth { get; } = WindowsDrives + Load("read-health.sh");

    public static string ReadContainers { get; } = Load("container-engines.sh") + Load("read-containers.sh");

    public static string ReadContainerStart(string engine, string container) =>
        $"ENGINE='{engine}'\nCONTAINER='{ToBase64(container)}'\n" + Load("read-container-start.sh");

    public static string ReadDiskCapacity { get; } = "device=$(df -P / | awk 'NR == 2 { print $1 }')\nsectors=$(cat \"/sys/class/block/${device##*/}/size\") && echo $((sectors * 512))";

    public static string EndProcesses(IReadOnlyList<(int Id, string Name)> processes) =>
        $"PROCESSES='{string.Join(' ', processes.Select(p => $"{p.Id}:{ToBase64(p.Name)}"))}'\n" + LoadMessages() + Load("end-processes.sh");

    public static string CreateUser(string user, string password) => $"LOGIN='{ToBase64(user)}'\nPASSWORD='{ToBase64(password)}'\n" + Load("create-user.sh");

    public static string SetDefaultUser(string user) => $"LOGIN='{ToBase64(user)}'\n" + Load("set-default-user.sh");

    public static string PowerOff { get; } = Load("power-off.sh");

    public static string Clean(string item, string projectsFolder) => $"ITEM='{ToBase64(item)}'\n" + LoadMessages() + WithProjectsFolder(projectsFolder, "clean.sh");

    public static string Repair(HealthTopic topic) => $"TOPIC={topic}\n" + Load("repair.sh");

    public static string StopSnapshot { get; } = Load("snapshot-stop.sh");
    public static string SnapshotExcludes { get; } = Load("snapshot-excludes.txt");

    public static string Snapshot(string name, SnapshotAccess access, params ReadOnlySpan<(string Name, string Value)> values)
    {
        var script = new StringBuilder("text() { printf %s \"$1\" | base64 -d; }\n");
        void Add(string variable, string value) => script.Append($"{variable}=$(text '{ToBase64(value)}')\n");
        Add("LOCATION", access.Folder);
        Add("RESTIC_PASSWORD", access.Password);
        foreach (var (variable, value) in values) Add(variable, value);
        return script + Load("snapshot-common.sh") + Load(name);
    }

    public static string InstallSnapshotTools => LoadMessages() + Load("snapshot-install.sh");

    public static string WriteAliasFile(string content) => $"CONTENT='{ToBase64(content)}'\n" + LoadMessages() + WithShellDetection("write-alias-file.sh");

    // Makes the shell read all of the script before running it. Otherwise a program that reads the standard input takes the rest
    // of the script away: docker.exe does, when Docker Desktop is not integrated with the distribution.
    public static string ReadWhole(string script) => $"{{\n{script}\n}}\n";

    // Runs a script without its standard input, which stays with the user. It travels in base64 because terminals and wsl.exe change some characters.
    public static string[] AsArguments(string script)
    {
        var decode = $"\"$(printf %s {ToBase64(script)} | base64 -d)\"";
        return ["sh", "-c", $"command -v bash >/dev/null 2>&1 && exec bash -c {decode}; exec sh -c {decode}"];
    }

    public static string ToBase64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private static string WithTool(string tool, string variable, string value) =>
        $"TOOL='{tool}'\n{variable}='{ToBase64(value)}'\n" + LoadMessages() + Load("package-manager.sh") + Load("tool-common.sh");

    private static string WithProjectsFolder(string folder, string name) => $"ROOT='{ToBase64(folder)}'\n" + Load("projects-folder.sh") + Load(name);

    private static string WithShellDetection(string name) => Load("detect-shell.sh") + Load("fish-quotes.sh") + Load(name);

    private static string LoadMessages()
    {
        using var stream = LocalizedResource.Open("Scripts.messages", ".sh");
        return Read(stream) + Load("stop-with.sh");
    }

    private static string Load(string name)
    {
        using var stream = typeof(ShellScripts).Assembly.GetManifestResourceStream($"Scripts.{name}")
            ?? throw new InvalidOperationException($"Missing embedded script: {name}");
        return Read(stream);
    }

    private static string Read(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
