using System.Globalization;
using System.Runtime.Versioning;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Domain.Distributions;
using Microsoft.Win32;

namespace Distrodeck.Infrastructure.Wsl;

[SupportedOSPlatform("windows")]
internal sealed class WslDistributionGateway(WslCli cli) : IDistributionGateway
{
    private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Lxss";
    private const string PartialFilePrefix = "partial-";

    private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PowerOff = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ShortOperation = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LongOperation = TimeSpan.FromHours(6);

    public IReadOnlyList<Distribution> ReadRegistered()
    {
        using var root = Registry.CurrentUser.OpenSubKey(RegistryPath);
        if (root is null) return [];
        var defaultId = root.GetValue("DefaultDistribution") as string;
        return [.. root.GetSubKeyNames().Select(id => Read(root, id, id == defaultId)).OfType<Distribution>()
            .OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public async Task<IReadOnlySet<string>> GetRunningNamesAsync()
    {
        try
        {
            return OutputParser.Names(await cli.ReadAsync(WslArguments.ListRunning, ListTimeout)).ToHashSet();
        }
        catch (WslException e) when (e is not (WslTimeoutException or WslNotRespondingException))
        {
            return new HashSet<string>(); // wsl.exe fails when nothing is running
        }
    }

    public async Task<IReadOnlyList<OnlineDistribution>> GetOnlineCatalogAsync() =>
        OutputParser.OnlineCatalog(await cli.ReadAsync(["--list", "--online"]));

    public Task InstallAsync(string onlineId, string name) => cli.ManageAsync(["--install", onlineId, "--name", name, "--no-launch"], LongOperation);

    public Task CreateUserAsync(string name, string user, string password) =>
        cli.RunScriptAsync(name, ShellScripts.CreateUser(user, password), ShortOperation, asRoot: true);

    public async Task<string> GetDefaultUserAsync(string name) => (await cli.RunInAsync(name, ["id", "-un"], ShortOperation)).Trim();

    public async Task SetDefaultUserAsync(string name, string user)
    {
        await cli.RunScriptAsync(name, ShellScripts.SetDefaultUser(user), ShortOperation, asRoot: true);
        await PowerOffAsync(name);
        await TerminateAsync(name);
    }

    public async Task<long> GetUsedBytesAsync(string name) =>
        long.Parse(await cli.RunScriptAsync(name, "df -Pk / | { read -r _; read -r _ _ used _; echo $used; }", ShortOperation), CultureInfo.InvariantCulture) * 1024;

    // The size of the device, because the file system reports less than what the disk can hold.
    public async Task<long> GetDiskCapacityAsync(string name) =>
        long.Parse(await cli.RunScriptAsync(name, ShellScripts.ReadDiskCapacity, ShortOperation), CultureInfo.InvariantCulture);

    public Task ResizeDiskAsync(string name, int gigabytes) => cli.ManageAsync(["--manage", name, "--resize", $"{gigabytes}GB"], LongOperation);

    public Task StartAsync(string name) => cli.RunInAsync(name, ["true"], ShortOperation);

    public Task SetDefaultAsync(string name) => cli.RunAsync(["--set-default", name]);

    public Task TerminateAsync(string name) => cli.RecoverAsync(["--terminate", name], ShortOperation);

    public async Task ShutdownAsync(bool isForced = false)
    {
        if (!isForced || !await TryForceShutdownAsync()) await cli.RecoverAsync(["--shutdown"], ShortOperation);
    }

    // The older versions of WSL do not know how to force it.
    private async Task<bool> TryForceShutdownAsync()
    {
        try
        {
            await cli.RecoverAsync(["--shutdown", "--force"], ShortOperation);
            return true;
        }
        catch (WslException e) when (e is not WslTimeoutException)
        {
            return false;
        }
    }

    public async Task UnregisterAsync(string name)
    {
        if ((await GetRunningNamesAsync()).Contains(name)) await PowerOffAsync(name);
        await cli.ManageAsync(["--unregister", name], TimeSpan.FromMinutes(10));
    }

    // WSL gives systemd ten seconds to stop, and no command for any distribution runs in the meantime. One that turned itself off
    // has nothing to wait for. Only for distributions without work to lose: the services are not stopped one by one.
    private async Task PowerOffAsync(string name)
    {
        try
        {
            await cli.TryScriptAsync(name, ShellScripts.PowerOff, PowerOff, asRoot: true);
        }
        catch (WslException)
        {
        }
    }

    public Task MoveAsync(string name, string folder) => cli.ManageAsync(["--manage", name, "--move", folder], LongOperation);

    public async Task ExportAsync(string name, string filePath)
    {
        var partial = Path.Combine(Path.GetDirectoryName(filePath)!, PartialFilePrefix + Path.GetFileName(filePath));
        File.Delete(partial);
        try
        {
            await cli.ManageAsync(WslArguments.Export(name, partial, BackupFormat.FromPath(filePath)), LongOperation);
            File.Move(partial, filePath, overwrite: true);
        }
        finally
        {
            File.Delete(partial);
        }
    }

    public Task ImportAsync(string name, string filePath) =>
        InNewFolderAsync(name, folder => cli.ManageAsync(WslArguments.Import(name, folder, filePath), LongOperation));

    public Task ImportInPlaceAsync(string name, string filePath) => cli.ManageAsync(["--import-in-place", name, filePath], ShortOperation);

    public Task CloneAsync(string name, string newName) => InNewFolderAsync(newName, async folder =>
    {
        try
        {
            await cli.PipeAsync(["--export", name, "-"], ["--import", newName, folder, "-"], LongOperation);
        }
        catch (WslException)
        {
            // WSL discards an incomplete copy by itself, except when it is interrupted.
            if (ReadRegistered().Any(d => d.Name == newName)) await UnregisterAsync(newName);
            throw;
        }
    });

    private static async Task InNewFolderAsync(string name, Func<string, Task> action)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wsl", name));
        try
        {
            await action(folder.FullName);
        }
        catch (WslException)
        {
            folder.Refresh();
            if (folder.Exists && !folder.EnumerateFileSystemInfos().Any()) folder.Delete();
            throw;
        }
    }

    private static Distribution? Read(RegistryKey root, string id, bool isDefault)
    {
        using var key = root.OpenSubKey(id);
        if (key?.GetValue("DistributionName") is not string name) return null;
        var folder = (key.GetValue("BasePath") as string ?? "").Replace(@"\\?\", "");
        var disk = new FileInfo(Path.Combine(folder, key.GetValue("VhdFileName") as string ?? "ext4.vhdx"));
        var icon = new FileInfo(Path.Combine(folder, "shortcut.ico"));
        var system = Distribution.FormatOperatingSystem(key.GetValue("Flavor") as string, key.GetValue("OsVersion") as string);
        return new(name, key.GetValue("Version") as int? ?? 2, isDefault, IsRunning: false, system, disk.FullName, disk.Exists ? disk.Length : 0, icon.Exists ? icon.FullName : null);
    }
}
