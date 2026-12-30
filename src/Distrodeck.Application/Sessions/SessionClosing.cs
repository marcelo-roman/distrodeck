namespace Distrodeck.Application.Sessions;

public enum LeftReason { UsedByAnotherSession, StartedAgain, NotKnown }

public sealed record LeftContainer(string Name, LeftReason Reason);

// What a session leaves on. The commands are the ones of a terminal outside the app, which may have ended.
public sealed record SessionClosing(IReadOnlyList<LeftContainer> Containers, IReadOnlyList<string> Commands)
{
    public static SessionClosing Nothing { get; } = new([], []);
}
