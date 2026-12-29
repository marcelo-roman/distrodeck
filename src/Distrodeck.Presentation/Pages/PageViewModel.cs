using CommunityToolkit.Mvvm.ComponentModel;

namespace Distrodeck.Presentation.Pages;

public abstract partial class PageViewModel : ObservableObject
{
    public abstract string Title { get; }
    public abstract string Glyph { get; }

    public virtual bool StartsSection => false;

    [ObservableProperty]
    public partial string? Badge { get; protected set; }

    public virtual void Open() => Refresh();

    public abstract void Refresh();

    public virtual void OnSampled(bool isWindowActive) { }
}
