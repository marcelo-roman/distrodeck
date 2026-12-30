namespace Distrodeck.Application.Sessions;

// A session belongs to a folder, so it survives a reading of the repositories and a change of their folder.
public sealed record SessionPlace(string Distribution, string Directory)
{
    public string Name => Directory[(Directory.LastIndexOf('/') + 1)..];
}
