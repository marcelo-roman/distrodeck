using Distrodeck.Application.Errors;

namespace Distrodeck.Application.Backups;

public sealed record BackupFile(string Path, long Bytes, DateTime CreatedAt);

public interface IBackupFiles
{
    IReadOnlyList<BackupFile> List(string folder);
    void Delete(string path);

    Task VerifyAsync(string path);
}
