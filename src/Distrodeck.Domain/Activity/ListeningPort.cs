namespace Distrodeck.Domain.Activity;

public sealed record PortsSnapshot(IReadOnlyList<ListeningPort> Ports, string Address);

public sealed record ListeningPort(int Number, string Address, int? ProcessId, string Program, string User, string Directory, string? Container)
{
    public string DisplayName => ProgramName.Describe(Program);

    private const int LastReservedPort = 1023;

    public bool IsSystem => Container is null && (ProcessId is null || Number <= LastReservedPort || User.StartsWith("systemd", StringComparison.Ordinal));
}
