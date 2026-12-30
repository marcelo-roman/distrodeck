namespace Distrodeck.Application.Sessions;

public sealed record SessionTab(string Id, Task<int> ExitCode);
