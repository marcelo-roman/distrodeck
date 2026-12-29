namespace Distrodeck.Application.Errors;

public class WslException(string message) : Exception(message);

public sealed class WslTimeoutException(TimeSpan timeout) : WslException($"No answer from WSL in {timeout.TotalSeconds:0} seconds.")
{
    public TimeSpan Timeout { get; } = timeout;
}

public sealed class WslNotRespondingException(DateTimeOffset since) : WslException("WSL is not responding.")
{
    public DateTimeOffset Since { get; } = since;
}

public sealed class NotEnoughSpaceException(long requiredBytes, long freeBytes) : WslException("Not enough disk space.")
{
    public long RequiredBytes { get; } = requiredBytes;
    public long FreeBytes { get; } = freeBytes;
}

public sealed class DiskInUseException() : WslException("The virtual disk is still in use.");

public sealed class DamagedBackupException() : WslException("The backup cannot be read back.");

public sealed class InvalidTemplateException() : WslException("This file is not an environment template.");

public sealed class ProgramNotFoundException(string program) : WslException($"{program} was not found.")
{
    public string Program { get; } = program;
}

public sealed class ManagedDistributionException(string owner) : WslException($"This distribution is managed by {owner}.")
{
    public string Owner { get; } = owner;
}
