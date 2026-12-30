namespace Distrodeck.Application.Errors;

// Without a name, the step is the editor.
public sealed class SessionStepException(string? step, IReadOnlyList<string> running, Exception cause)
    : WslException(step is null ? cause.Message : $"{step}: {cause.Message}")
{
    public string? Step { get; } = step;
    public IReadOnlyList<string> Running { get; } = running;
    public Exception Cause { get; } = cause;
}

public sealed class SessionNotClosedException(IReadOnlyList<string> running, Exception cause) : WslException($"{string.Join(", ", running)}: {cause.Message}")
{
    public IReadOnlyList<string> Running { get; } = running;
    public Exception Cause { get; } = cause;
}

public sealed class CommandFailedException(int exitCode) : WslException($"Exit code {exitCode}.")
{
    public int ExitCode { get; } = exitCode;
}

public sealed class DistributionStoppedException(string distribution) : WslException($"{distribution} is stopped.")
{
    public string Distribution { get; } = distribution;
}
