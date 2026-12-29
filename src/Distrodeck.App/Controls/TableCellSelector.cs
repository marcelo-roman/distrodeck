using System.Windows;
using System.Windows.Controls;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.App.Controls;

public sealed class TableCellSelector : DataTemplateSelector
{
    public DataTemplate? Name { get; set; }
    public DataTemplate? Value { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item is RowViewModel ? Name : Value;
}
