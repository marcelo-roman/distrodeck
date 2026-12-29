namespace Distrodeck.Application.Errors;

public enum SnapshotFailure { WrongPassword, RepositoryNotFound, FolderNotFound, Locked, MissingUnpacker, Damaged }

public sealed class SnapshotException(SnapshotFailure failure) : WslException($"The copy of the files failed: {failure}.")
{
    public SnapshotFailure Failure { get; } = failure;
}
