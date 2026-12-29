using System.Runtime.InteropServices;
using System.Windows;
using Distrodeck.Presentation.Dialogs;

namespace Distrodeck.App.Services;

internal sealed class WpfClipboard : IClipboard
{
    public bool TrySetText(string text)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true);
            return true;
        }
        catch (COMException)
        {
            return false;
        }
    }
}
