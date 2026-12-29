using Distrodeck.Application.Commands;
using Distrodeck.Domain.Audit;

namespace Distrodeck.Presentation.Tools;

public sealed record ToolJob(string Key, string Title, string Distribution, IReadOnlyList<TerminalStep> Steps, AuditAction Action, string Target, string Detail = "");

public enum ToolJobState { Waiting, Running, Done }
