using System.Windows.Controls;
using System.Windows;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.ViewModels;

namespace StoreManagement.Desktop.Views;

public partial class PurchasingView : UserControl
{
    public PurchasingView()
    {
        InitializeComponent();
        Loaded += (_,_) =>
        {
            bool ar = Loc.Instance.IsArabic;
            ShowLots.Content = ar ? "الصلاحية والمرتجع والهالك" : "Expiry, returns and waste";
            PackColumn.Header = ar ? "قطع / كرتونة" : "Pieces / carton";
            BatchColumn.Header = ar ? "التشغيلة" : "Batch";
            ExpiryColumn.Header = ar ? "الصلاحية Y-M-D" : "Expiry Y-M-D";
        };
    }

    private async void OpenLots(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PurchasingViewModel vm || vm.IsPostingReceipt) return;
        var window = new LotWindow(vm.Lots) { Owner = Window.GetWindow(this) };
        window.ShowDialog();
        if (window.Changed) await vm.LoadAsync();
    }
}
