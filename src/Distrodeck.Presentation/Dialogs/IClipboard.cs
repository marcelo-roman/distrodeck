namespace Distrodeck.Presentation.Dialogs;

public interface IClipboard
{
    bool TrySetText(string text);
}
