namespace Distrodeck.Domain.Audit;

public enum AuditAction
{
    WslStarted, WslStopped, WslShutDown, WslRestarted, WslUpdated, WslLimitsChanged,
    DistributionStarted, DistributionStopped, DistributionRestarted, DistributionCreated, DistributionCloned, DistributionImported,
    DistributionExported, DistributionMoved, DistributionDeleted, DefaultDistributionChanged, DiskGrown, DiskCompacted,
    BackupMade, BackupDeleted, FilesCopied, FilesRestored,
    ToolInstalled, ToolUpdated, ToolRemoved, PackagesUpdated, TemplateApplied,
    CommandRun, SessionOpened, SessionClosed, ContainerStarted, ContainerStopped, ProcessEnded, Cleaned, Repaired, AliasSaved, AliasDeleted,
    AppUpdated, HistoryCleared,
}

public enum AuditOutcome { Succeeded, Failed, Stopped, Opened }

public enum AuditOrigin { User, Automatic, Observed }

public sealed record AuditEntry(DateTimeOffset At, AuditAction Action, string Target = "", AuditOutcome Outcome = AuditOutcome.Succeeded,
    AuditOrigin Origin = AuditOrigin.User, double Seconds = 0, string Detail = "", string Error = "");
