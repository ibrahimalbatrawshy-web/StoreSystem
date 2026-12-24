using System.Windows.Controls;

namespace StoreManagement.Desktop.Views;

public partial class ProductsView : UserControl
{
    private async void EditOffer(object sender, System.Windows.RoutedEventArgs e)
    {
        if (ProductGrid.SelectedItem is not ViewModels.ProductListRow row)
        {
            System.Windows.MessageBox.Show(Localization.Loc.Instance.IsArabic ? "اختار صنف من القائمة الأول" : "Select a product first");
            return;
        }
        if (DataContext is ViewModels.ProductsViewModel vm) await vm.EditOfferAsync(row);
    }
    public ProductsView() => InitializeComponent();
}
