namespace Distrodeck.Application.Updates;

public sealed record AppRelease(Version Version, string? SetupAddress = null, string? SetupHash = null);
