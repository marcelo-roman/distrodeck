using Distrodeck.Application.Settings;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.Presentation.Shell;

// Keeps the order of the columns, the sorting and the size of the page of each table.
public sealed class TableMemory(ISettingsStore settings)
{
    public void Follow(IEnumerable<PageViewModel> pages)
    {
        foreach (var (name, table) in pages.OfType<ListPageViewModel>().SelectMany(p => p.Tables))
        {
            if (settings.Current.Tables.TryGetValue(name, out var preferences)) table.Restore(preferences);
            table.PreferencesChanged += (_, _) =>
            {
                settings.Current.Tables[name] = table.Preferences;
                settings.Save();
            };
        }
    }
}
