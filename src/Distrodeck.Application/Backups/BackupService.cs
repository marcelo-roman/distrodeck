using System.Globalization;
using System.Text.RegularExpressions;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Distributions;

namespace Distrodeck.Application.Backups;

public sealed partial class BackupService(DistributionService distributions, IBackupFiles files, ISettingsStore settings, AuditTrail audit, TimeProvider clock)
{
    public BackupPlan Plan => settings.Current.Backup;
    public IReadOnlyList<string> Due => Plan.FindDue(Now);

    private DateTime Now => clock.GetLocalNow().DateTime;

    public IReadOnlyList<BackupFile> List() => Plan.Folder.Length == 0 ? [] : [.. files.List(Plan.Folder).OrderByDescending(f => f.CreatedAt)];

    public void Delete(BackupFile file) => audit.Track(AuditAction.BackupDeleted, Path.GetFileName(file.Path), () => files.Delete(file.Path), file.Path);

    public void Configure(Action<BackupPlan> change)
    {
        change(Plan);
        settings.Save();
    }

    public async Task<string> RunAsync(Distribution distribution)
    {
        var path = Path.Combine(Plan.Folder, $"{distribution.Name}-auto-{Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.tar.gz");
        await audit.TrackAsync(AuditAction.BackupMade, distribution.Name, () => MakeAsync(distribution, path), path);
        return path;
    }

    private async Task MakeAsync(Distribution distribution, string path)
    {
        await distributions.ExportAsync(distribution, path);
        try
        {
            await files.VerifyAsync(path);
        }
        catch (DamagedBackupException)
        {
            files.Delete(path);
            throw;
        }

        Configure(p => p.LastRuns[distribution.Name] = Now);
        foreach (var old in files.List(Plan.Folder).Where(f => IsAutomatic(f, distribution.Name)).OrderByDescending(f => Path.GetFileName(f.Path), StringComparer.Ordinal).Skip(Plan.Keep))
            files.Delete(old.Path);
    }

    public bool IsAutomatic(BackupFile file) => Plan.Distributions.Any(d => IsAutomatic(file, d));

    public static bool IsAutomatic(BackupFile file, string distribution) =>
        Path.GetFileName(file.Path) is var name && name.StartsWith($"{distribution}-auto-", StringComparison.Ordinal) && AutomaticSuffix().IsMatch(name[(distribution.Length + 6)..]);

    [GeneratedRegex(@"^\d{8}-\d{6}\.tar\.gz\z")]
    private static partial Regex AutomaticSuffix();
}
