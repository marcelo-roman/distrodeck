using System.ComponentModel;
using Distrodeck.Application.Errors;
using Distrodeck.Domain.Distributions;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Common;

public static class ErrorDescriber
{
    public static bool IsExpected(Exception error) => error is WslException or Win32Exception or IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException;

    public static string Describe(Exception error) => error switch
    {
        WslTimeoutException e => Strings.ErrorTimeout.With(e.Timeout.TotalSeconds),
        WslNotRespondingException e => Strings.ErrorNotResponding.With(e.Since.LocalDateTime),
        NotEnoughSpaceException e => Strings.ErrorSpace.With(e.RequiredBytes.ToGigabytes(), e.FreeBytes.ToGigabytes()),
        ManagedDistributionException e => Strings.ErrorManaged.With(e.Owner),
        DiskInUseException => Strings.ErrorDiskInUse,
        ProgramNotFoundException e => Strings.ErrorProgramNotFound.With(e.Program),
        DamagedBackupException => Strings.ErrorDamagedBackup,
        SessionStepException e => Describe(e),
        SessionNotClosedException e => Strings.SessionNotClosed.With(string.Join(", ", e.Running), Describe(e.Cause)),
        CommandFailedException e => Strings.ErrorCommandFailed.With(e.ExitCode),
        DistributionStoppedException e => Strings.ErrorDistributionStopped.With(e.Distribution),
        SnapshotException e => Describe(e.Failure),
        InvalidTemplateException => Strings.ErrorTemplate,
        HttpRequestException => Strings.ErrorDownload,
        InvalidDataException => Strings.ErrorDamagedDownload,
        _ => Strings.ErrorGeneric.With(error.Message),
    };

    private static string Describe(SessionStepException error)
    {
        var text = error.Step is null ? Describe(error.Cause) : Strings.SessionStepFailed.With(error.Step, Describe(error.Cause));
        return error.Running.Count == 0 ? text : $"{text}\n{Strings.RunningNow.With(string.Join(", ", error.Running))}";
    }

    private static string Describe(SnapshotFailure failure) => failure switch
    {
        SnapshotFailure.WrongPassword => Strings.SnapshotWrongPassword,
        SnapshotFailure.RepositoryNotFound => Strings.SnapshotRepositoryNotFound,
        SnapshotFailure.FolderNotFound => Strings.SnapshotFolderNotFound,
        SnapshotFailure.Locked => Strings.SnapshotLocked,
        SnapshotFailure.MissingUnpacker => Strings.SnapshotMissingUnpacker,
        _ => Strings.SnapshotDamaged,
    };

    public static string? Describe(AliasError? error) => error switch
    {
        AliasError.InvalidName => Strings.AliasInvalidName,
        AliasError.EmptyCommand => Strings.CommandRequired,
        AliasError.MultilineCommand => Strings.AliasMultiline,
        _ => null,
    };

    public static string? Describe(DistributionNameError? error) => error switch
    {
        DistributionNameError.InvalidCharacters => Strings.DistributionInvalidName,
        DistributionNameError.AlreadyExists => Strings.DistributionNameTaken,
        _ => null,
    };
}
