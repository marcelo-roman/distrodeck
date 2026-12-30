using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Audit;

internal static class AuditTexts
{
    public static string Describe(AuditEntry entry) => Format(entry).With(entry.Target);

    private static string Format(AuditEntry entry) => entry.Action switch
    {
        AuditAction.WslStarted => entry.Origin is AuditOrigin.Observed ? Strings.AuditWslTurnedOn : Strings.AuditWslStarted,
        AuditAction.WslStopped => entry.Origin is AuditOrigin.Observed ? Strings.AuditWslTurnedOff : Strings.AuditWslShutDown,
        AuditAction.WslShutDown => Strings.AuditWslShutDown,
        AuditAction.WslRestarted => Strings.AuditWslRestarted,
        AuditAction.WslUpdated => Strings.AuditWslUpdated,
        AuditAction.WslLimitsChanged => Strings.AuditWslLimitsChanged,
        AuditAction.DistributionStarted => Strings.AuditDistributionStarted,
        AuditAction.DistributionStopped => Strings.AuditDistributionStopped,
        AuditAction.DistributionRestarted => Strings.AuditDistributionRestarted,
        AuditAction.DistributionCreated => Strings.AuditDistributionCreated,
        AuditAction.DistributionCloned => Strings.AuditDistributionCloned,
        AuditAction.DistributionImported => Strings.AuditDistributionImported,
        AuditAction.DistributionExported => Strings.AuditDistributionExported,
        AuditAction.DistributionMoved => Strings.AuditDistributionMoved,
        AuditAction.DistributionDeleted => Strings.AuditDistributionDeleted,
        AuditAction.DefaultDistributionChanged => Strings.AuditDefaultDistributionChanged,
        AuditAction.DiskGrown => Strings.AuditDiskGrown,
        AuditAction.DiskCompacted => Strings.AuditDiskCompacted,
        _ => FormatContent(entry.Action),
    };

    private static string FormatContent(AuditAction action) => action switch
    {
        AuditAction.BackupMade => Strings.AuditBackupMade,
        AuditAction.BackupDeleted => Strings.AuditBackupDeleted,
        AuditAction.FilesCopied => Strings.AuditFilesCopied,
        AuditAction.FilesRestored => Strings.AuditFilesRestored,
        AuditAction.ToolInstalled => Strings.AuditToolInstalled,
        AuditAction.ToolUpdated => Strings.AuditToolUpdated,
        AuditAction.ToolRemoved => Strings.AuditToolRemoved,
        AuditAction.PackagesUpdated => Strings.AuditPackagesUpdated,
        AuditAction.TemplateApplied => Strings.AuditTemplateApplied,
        AuditAction.CommandRun => Strings.AuditCommandRun,
        AuditAction.SessionOpened => Strings.AuditSessionOpened,
        AuditAction.SessionClosed => Strings.AuditSessionClosed,
        AuditAction.ContainerStarted => Strings.AuditContainerStarted,
        AuditAction.ContainerStopped => Strings.AuditContainerStopped,
        AuditAction.ProcessEnded => Strings.AuditProcessEnded,
        AuditAction.Cleaned => Strings.AuditCleaned,
        AuditAction.Repaired => Strings.AuditRepaired,
        AuditAction.AliasSaved => Strings.AuditAliasSaved,
        AuditAction.AliasDeleted => Strings.AuditAliasDeleted,
        AuditAction.AppUpdated => Strings.AuditAppUpdated,
        _ => Strings.AuditHistoryCleared,
    };

    public static string Describe(AuditOutcome outcome) => outcome switch
    {
        AuditOutcome.Failed => Strings.OutcomeFailed,
        AuditOutcome.Stopped => Strings.OutcomeStopped,
        AuditOutcome.Opened => Strings.OutcomeOpened,
        _ => Strings.OutcomeSucceeded,
    };

    public static string Describe(AuditOrigin origin) => origin switch
    {
        AuditOrigin.Automatic => Strings.OriginAutomatic,
        AuditOrigin.Observed => Strings.OriginOutside,
        _ => Strings.OriginYou,
    };

    public static string GlyphOf(AuditOutcome outcome) => outcome switch
    {
        AuditOutcome.Failed => Glyphs.Error,
        AuditOutcome.Stopped => Glyphs.Interrupted,
        AuditOutcome.Opened => Glyphs.Terminal,
        _ => Glyphs.Success,
    };
}
