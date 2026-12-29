using System.Security.Cryptography;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Snapshots;

namespace Distrodeck.Application.Snapshots;

public sealed class SnapshotService(ISnapshotGateway gateway, ISecretStore secrets, ISettingsStore settings, AuditTrail audit, TimeProvider clock)
{
    private const string PasswordName = "snapshots.password";

    private const string PasswordAlphabet = "abcdefghjkmnpqrstuvwxyz23456789";

    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(7);

    public SnapshotPlan Plan => settings.Current.Snapshots;
    public bool IsConfigured => Plan.Folder.Length > 0 && Password.Length > 0;
    public bool IsDue => IsConfigured && Plan.IsDue(Now);
    public string Password => secrets.Get(PasswordName) ?? "";

    private DateTime Now => clock.GetLocalNow().DateTime;
    private SnapshotAccess Access => new(Plan.Folder, Password);

    public static string CreatePassword() =>
        string.Join('-', Enumerable.Range(0, 5).Select(_ => RandomNumberGenerator.GetString(PasswordAlphabet, 5)));

    public async Task ConnectAsync(string distribution, SnapshotAccess access, int everyDays, bool isEnabled)
    {
        await gateway.PrepareAsync(distribution);
        await gateway.ConnectAsync(distribution, access);
        secrets.Set(PasswordName, access.Password);
        if (Plan.Folder != access.Folder || Plan.Distribution != distribution) (Plan.LastRunAt, Plan.LastCheckAt) = (null, null);
        (Plan.Distribution, Plan.Folder, Plan.EveryDays, Plan.IsEnabled) = (distribution, access.Folder, everyDays, isEnabled);
        settings.Save();
    }

    public async Task<SnapshotResult> CreateAsync(IProgress<SnapshotProgress> progress)
    {
        SnapshotResult? result = null;
        await audit.TrackAsync(AuditAction.FilesCopied, Plan.Distribution, async () => result = await gateway.CreateAsync(Plan.Distribution, Access, progress), Plan.Folder);
        Plan.LastRunAt = Now;
        settings.Save();
        return result!;
    }

    public async Task MaintainIfDueAsync()
    {
        if (Plan.LastCheckAt is { } last && Now - last < CheckInterval) return;
        await gateway.MaintainAsync(Plan.Distribution, Access);
        Plan.LastCheckAt = Now;
        settings.Save();
    }

    public Task StopAsync() => gateway.StopAsync(Plan.Distribution);
    public Task<IReadOnlyList<Snapshot>> GetAllAsync() => gateway.GetAllAsync(Plan.Distribution, Access);
    public Task<IReadOnlyList<SnapshotEntry>> GetEntriesAsync(Snapshot snapshot, string folder) => gateway.GetEntriesAsync(Plan.Distribution, Access, snapshot.Id, folder);

    public async Task<string> RestoreAsync(Snapshot snapshot, SnapshotEntry entry, bool toOriginalPlace)
    {
        var place = "";
        await audit.TrackAsync(AuditAction.FilesRestored, Plan.Distribution, async () => place = await gateway.RestoreAsync(Plan.Distribution, Access, snapshot.Id, entry, toOriginalPlace), entry.Path);
        return place;
    }
}
