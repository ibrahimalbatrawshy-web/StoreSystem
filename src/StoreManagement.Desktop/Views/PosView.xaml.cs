using System.Windows;
using System.Windows.Controls;
using StoreManagement.Desktop.ViewModels;

namespace StoreManagement.Desktop.Views;

public partial class PosView : UserControl
{
    public PosView() => InitializeComponent();

    private void PosView_Loaded(object sender, RoutedEventArgs e)
    {
        if (ProductSearch.IsVisible)
            ProductSearch.Focus();
    }

    private void QuickItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: PosCatalogItem item } && DataContext is PosViewModel vm)
        {
            vm.AddCatalogItem(item);
            ProductSearch.Focus();
        }
    }
}
