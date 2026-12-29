using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Dialogs;

internal static class ClipboardExtensions
{
    public static void CopyAndNotify(this IClipboard clipboard, string text, Notifier notifier)
    {
        if (clipboard.TrySetText(text)) notifier.Show(Strings.Copied);
        else notifier.Show(Strings.ClipboardBusy, NotificationKind.Error);
    }
}
