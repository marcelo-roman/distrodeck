using System.Globalization;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Snapshots;
using Distrodeck.Domain.Snapshots;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslSnapshotGateway(WslCli cli, TimeProvider clock) : ISnapshotGateway
{
    private const string RestoredFolder = "restored";

    private static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan TransferTimeout = TimeSpan.FromHours(12);

    public Task PrepareAsync(string distribution) => RunAsync(distribution, ShellScripts.InstallSnapshotTools, InstallTimeout);

    public Task ConnectAsync(string distribution, SnapshotAccess access) =>
        RunAsync(distribution, ShellScripts.Snapshot("snapshot-connect.sh", access), ReadTimeout);

    public async Task<SnapshotResult> CreateAsync(string distribution, SnapshotAccess access, IProgress<SnapshotProgress> progress)
    {
        var reader = new SnapshotParser.CopyReader(progress);
        var script = ShellScripts.Snapshot("snapshot-create.sh", access, ("DISTRIBUTION", distribution), ("EXCLUDES", ShellScripts.SnapshotExcludes));
        await TranslateAsync(async () =>
        {
            await cli.FollowScriptAsync(distribution, script, reader.Read);
            return "";
        });
        return reader.Result;
    }

    public Task StopAsync(string distribution) => cli.RunScriptAsync(distribution, ShellScripts.StopSnapshot);

    public Task MaintainAsync(string distribution, SnapshotAccess access) =>
        RunAsync(distribution, ShellScripts.Snapshot("snapshot-maintain.sh", access, ("DISTRIBUTION", distribution)), TransferTimeout);

    public async Task<IReadOnlyList<Snapshot>> GetAllAsync(string distribution, SnapshotAccess access) =>
        SnapshotParser.Snapshots(await RunAsync(distribution, ShellScripts.Snapshot("snapshot-list.sh", access), ReadTimeout));

    public async Task<IReadOnlyList<SnapshotEntry>> GetEntriesAsync(string distribution, SnapshotAccess access, string snapshotId, string folder) =>
        SnapshotParser.Entries(await RunAsync(distribution, ShellScripts.Snapshot("snapshot-entries.sh", access, ("ID", snapshotId), ("FOLDER", folder)), ReadTimeout), folder);

    public async Task<string> RestoreAsync(string distribution, SnapshotAccess access, string snapshotId, SnapshotEntry entry, bool toOriginalPlace)
    {
        var script = ShellScripts.Snapshot("snapshot-restore.sh", access,
            ("ID", snapshotId), ("ENTRY", entry.Path), ("TYPE", entry.IsFolder ? "folder" : "file"), ("PLACE", toOriginalPlace ? "original" : "separate"),
            ("RESTORED", RestoredFolder), ("STAMP", clock.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)));
        return (await RunAsync(distribution, script, TransferTimeout)).Trim();
    }

    private Task<string> RunAsync(string distribution, string script, TimeSpan timeout) =>
        TranslateAsync(() => cli.RunScriptAsync(distribution, script, timeout));

    private static async Task<string> TranslateAsync(Func<Task<string>> action)
    {
        try
        {
            return await action();
        }
        catch (WslException e) when (e is not (WslTimeoutException or WslNotRespondingException))
        {
            throw SnapshotParser.Failure(e.Message);
        }
    }
}
