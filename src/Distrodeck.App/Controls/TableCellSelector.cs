using System.Windows;
using System.Windows.Controls;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.App.Controls;

public sealed class TableCellSelector : DataTemplateSelector
{
    public DataTemplate? Name { get; set; }
    public DataTemplate? Value { get; set; }
    public DataTemplate? Icons { get; set; }
    public DataTemplate? Meter { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
    {
        RowViewModel => Name,
        TableCell { Kind: TableCellKind.Icons } => Icons,
        TableCell { Kind: TableCellKind.Meter } => Meter,
        _ => Value,
    };
}
