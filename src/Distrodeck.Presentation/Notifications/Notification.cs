using Distrodeck.Presentation.Common;

namespace Distrodeck.Presentation.Notifications;

public enum NotificationKind { Success, Error, Progress }

public sealed record Notification(string Text, NotificationKind Kind)
{
    public string Glyph => Kind switch
    {
        NotificationKind.Error => Glyphs.Error,
        NotificationKind.Progress => Glyphs.Progress,
        _ => Glyphs.Success,
    };
}
