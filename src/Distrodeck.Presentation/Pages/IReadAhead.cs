namespace Distrodeck.Presentation.Pages;

// A page whose reading is ready before the user opens it.
public interface IReadAhead
{
    bool IsDue { get; }

    Task ReadAheadAsync();
}
