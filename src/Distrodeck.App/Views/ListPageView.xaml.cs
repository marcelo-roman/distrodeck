using System.Windows.Controls;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.App.Views;

public partial class ListPageView : UserControl, ISearchable
{
    public ListPageView()
    {
        InitializeComponent();
        Search.MovedDown += (_, _) => Rows.FocusFirstRow();
        Search.Submitted += (_, _) => (DataContext as ListPageViewModel)?.Rows.FirstOrDefault()?.PrimaryCommand?.Execute(null);
    }

    public void FocusSearch() => Search.FocusInput();
}
