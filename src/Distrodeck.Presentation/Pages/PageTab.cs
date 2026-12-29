using CommunityToolkit.Mvvm.ComponentModel;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Pages;

// One of the tables of a page that has several.
public sealed partial class PageTab(string key, string title, string glyph, TableViewModel table) : ObservableObject
{
    public string Key { get; } = key;
    public string Title { get; } = title;
    public string Glyph { get; } = glyph;
    public TableViewModel Table { get; } = table;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label))]
    public partial int? Count { get; set; }

    public string Label => Count is { } count ? $"{Title} ({count})" : Title;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
