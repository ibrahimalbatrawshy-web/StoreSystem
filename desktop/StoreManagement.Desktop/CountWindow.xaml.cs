using System.Globalization;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.ViewModels;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class CountWindow : Window
{
    private readonly StockCountService counts;
    private CountSheet? sheet;
    private List<Line> items = [];
    private bool posting;
    private static string T(string ar, string en) => Loc.Instance.IsArabic ? ar : en;

    private sealed class Line(CountItem item, Action changed) : ViewModelBase
    {
        public CountItem Item => item;
        private string input = "";
        public string Input
        {
            get => input;
            set
            {
                if (!SetProperty(ref input, value)) return;
                OnPropertyChanged(nameof(Difference));
                changed();
            }
        }
        public bool Filled => !string.IsNullOrWhiteSpace(Input);
        public decimal? Value
        {
            get
            {
                var text = string.Concat(Input.Trim().Select(c => char.IsDigit(c) ? (char)('0' + char.GetNumericValue(c)) : c))
                    .Replace('٫', '.').Replace(',', '.');
                return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    && value <= 999999999999999m && decimal.Round(value, Math.Min(3, Item.Scale)) == value ? value : null;
            }
        }
        public string Difference => !Filled ? "" : Value is decimal n ? (n - Item.Quantity).ToString("+0.###;-0.###;0") : "⚠";
    }

    public CountWindow(StockCountService service)
    {
        counts = service;
        InitializeComponent();
        FlowDirection = Loc.Instance.FlowDirection;
        Title = Heading.Text = Loc.Instance["CountStock"];
        Hint.Text = T("اكتب الكمية الفعلية بالوحدة الأساسية لحد ١٠٠ صنف. سيب الخانة فاضية لاستبعاد الصنف، واكتب ٠ لو خلص.",
            "Count up to 100 products in base units. Leave blank to skip a product or enter 0 for empty stock.");
        SearchLabel.Text = T("الكود أو الاسم أو الباركود", "SKU, name or barcode");
        ReasonLabel.Text = T("سبب الجرد", "Reason");
        Entered.Content = T("الأصناف المعدودة فقط", "Counted only");
        Post.Content = T("ترحيل الجرد", "Post count");
        var headers = Loc.Instance.IsArabic ? new[] { "الكود", "الصنف", "الوحدة", "الرصيد", "الفعلي", "الفرق" }
            : new[] { "SKU", "Product", "Unit", "On hand", "Count", "Variance" };
        for (var i = 0; i < headers.Length; i++) Rows.Columns[i].Header = headers[i];
        Form.IsEnabled = false;
        Loaded += Load;
        Closing += (_, e) => e.Cancel = posting || (DialogResult != true && items.Any(i => i.Filled) &&
            !Confirm(T("إلغاء الجرد من غير حفظ؟", "Discard this count?")));
    }

    private async void Load(object sender, RoutedEventArgs e)
    {
        try
        {
            sheet = await counts.LoadAsync(Loc.Instance.IsArabic);
            Heading.Text = $"{Title}  ·  {sheet.Warehouse}";
            items = sheet.Items.Select(i => new Line(i, Summarize)).ToList();
            Rows.ItemsSource = items;
            Form.IsEnabled = true;
            Summarize();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Count load failed");
            Status.Text = T("تعذّر تحميل المخزن الافتراضي.", "Cannot load the default warehouse.");
        }
    }

    private void Search_Changed(object sender, RoutedEventArgs e)
    {
        if (sheet == null) return;
        var term = Search.Text.Trim();
        Rows.ItemsSource = items.Where(i => (Entered.IsChecked != true || i.Filled) &&
            (i.Item.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             i.Item.SKU.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             (sheet.Barcodes.TryGetValue(i.Item.ProductId, out var codes) && codes.Any(c => c.Contains(term))))).ToList();
    }

    private void Summarize()
    {
        var filled = items.Where(i => i.Filled).ToList();
        var invalid = filled.Count(i => i.Value == null);
        Post.IsEnabled = filled.Count is > 0 and <= 100 && invalid == 0;
        var less = filled.Count(i => i.Value < i.Item.Quantity);
        var more = filled.Count(i => i.Value > i.Item.Quantity);
        Status.Text = T($"المعدود {filled.Count}/100   •   أصناف بعجز {less}   •   أصناف بزيادة {more}   •   كميات غير صالحة {invalid}",
            $"Counted {filled.Count}/100   •   Short {less}   •   Surplus {more}   •   Invalid {invalid}");
    }

    private bool Confirm(string message) => MessageBox.Show(this, message, Title, MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private async void Post_Click(object sender, RoutedEventArgs e)
    {
        if (sheet == null || posting) return;
        if (string.IsNullOrWhiteSpace(Reason.Text))
        {
            Status.Text = T("اكتب سبب الجرد.", "Enter the reason for this count.");
            Reason.Focus();
            return;
        }
        Summarize();
        if (!Post.IsEnabled || !Confirm(Status.Text + "\n" + T("تحديث أرصدة كل الأصناف المعدودة، بما فيها المخفية بالبحث؟",
            "Update all counted products, including those hidden by search?"))) return;
        var lines = items.Where(i => i.Filled).Select(i => new CountInput(i.Item, i.Value!.Value)).ToList();
        Form.IsEnabled = false;
        posting = true;
        try
        {
            var number = await counts.PostAsync(sheet.WarehouseId, lines, Reason.Text);
            MessageBox.Show(this, T("تم ترحيل الجرد ", "Count posted ") + number, Title);
            posting = false;
            DialogResult = true;
        }
        catch (DbUpdateConcurrencyException)
        {
            Status.Text = T("الرصيد اتغيّر. اقفل الجرد وافتحه تاني لمراجعة الأرصدة.", "Stock changed. Reopen the count to review current balances.");
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Stock count failed");
            Status.Text = T("تعذّر الترحيل. راجع الكميات المحجوزة والصلاحيات والاتصال.", "Posting failed. Check reserved quantities, access and connection.");
        }
        finally { posting = false; Form.IsEnabled = true; }
    }
}
