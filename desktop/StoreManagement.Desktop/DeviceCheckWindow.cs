using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using StoreManagement.Desktop.Services;
using StoreManagement.Persistence.Application.DTOs;

namespace StoreManagement.Desktop;

internal sealed class DeviceCheckWindow : Window
{
    private static PostedSaleDto Example() => new(0, "TEST-001", DateTime.UtcNow, 11.11m, 2m, 0m,
        "حساب تجريبي", "آجل", [new(1, 1, "QA-0001", "سكر ٥٠٠ جم", "عبوة", 1m, 11.11m)]);

    internal static void CheckReceipt()
    {
        var document = ReceiptPrintService.CreateReceipt(Example(), true);
        var text = new TextRange(document.ContentStart, document.ContentEnd).Text;
        var paginator = ((IDocumentPaginatorSource)document).DocumentPaginator;
        paginator.PageSize = new Size(300, 700);
        if (!text.Contains("TEST-001") || !text.Contains(9.11m.ToString("N2")) ||
            paginator.GetPage(0) == DocumentPage.Missing)
            throw new InvalidOperationException("Receipt rendering failed.");
    }

    public DeviceCheckWindow()
    {
        Title = "دكّانجي | Dokkanji • فحص الأجهزة";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        FlowDirection = FlowDirection.RightToLeft;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(Brand.Logo(140));
        var expected = new TextBox { FlowDirection = FlowDirection.LeftToRight, MaxLength = 128 };
        var scanned = new TextBox { FlowDirection = FlowDirection.LeftToRight, MaxLength = 128 };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 12) };
        panel.Children.Add(new TextBlock { Text = "اكتب رقم الباركود المطبوع على المنتج" });
        panel.Children.Add(expected);
        panel.Children.Add(new TextBlock { Text = "امسح نفس المنتج هنا بقارئ يرسل Enter" });
        panel.Children.Add(scanned);
        panel.Children.Add(status);
        expected.TextChanged += (_, _) => status.Text = "";
        scanned.TextChanged += (_, _) => status.Text = "";
        scanned.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            status.Text = !string.IsNullOrWhiteSpace(expected.Text) && expected.Text == scanned.Text
                ? "الرقم مطابق وتم استقبال Enter." : "راجع الرقم وإعدادات القارئ.";
            scanned.SelectAll();
            e.Handled = true;
        };
        var print = new Button { Content = "طباعة إيصال اختبار بدون تسجيل بيع", Padding = new Thickness(10) };
        print.Click += (_, _) =>
        {
            try
            {
                status.Text = new ReceiptPrintService().PrintSaleReceipt(Example(), isReprint: true)
                    ? "اتأكد إن العربي واضح والمتبقي 9.11 ظاهر بالكامل على الورق." : "تم إلغاء الطباعة.";
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };
        panel.Children.Add(print);
        Content = panel;
    }
}
