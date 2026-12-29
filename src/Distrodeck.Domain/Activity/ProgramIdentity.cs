namespace Distrodeck.Domain.Activity;

// The name people know a program by, and the family it belongs to, which chooses its icon.
public sealed record ProgramIdentity(string Name, string? Family = null);
