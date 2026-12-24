using System.Windows;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class BusinessWindow : Window
{
    private readonly BusinessReportService service;
    private List<DebtItem> debts = [];
    private bool busy;
    private static string T(string ar, string en) => Loc.Instance.IsArabic ? ar : en;
    private sealed record Metric(string Title, string Amount);

    public BusinessWindow(BusinessReportService service)
    {
        this.service = service;
        InitializeComponent();
        FlowDirection = Loc.Instance.FlowDirection;
        Title = Heading.Text = Loc.Instance["BusinessReports"];
        Profit.Header = T("أرباح الفترة", "Period earnings");
        Aging.Header = T("أعمار الديون الحالية", "Current invoice aging");
        FromLabel.Text = T("من", "From");
        ToLabel.Text = T("إلى", "Through");
        From.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        To.SelectedDate = DateTime.Today;
        Calculate.Content = T("عرض التقرير", "Run report");
        NetLabel.Text = T("صافي الربح التقديري بعد المصروفات", "Estimated profit after expenses");
        Refresh.Content = T("تحديث", "Refresh");
        Late.Content = T("المتأخر فقط", "Overdue only");
        Side.ItemsSource = new[] { T("ليّ عند العملاء", "Receivables"), T("عليّ للموردين", "Payables") };
        Bucket.ItemsSource = new[] { T("كل الأعمار", "All ages"), T("حتى ٣٠ يوم", "0–30 days"),
            T("٣١ إلى ٦٠ يوم", "31–60 days"), T("أكثر من ٦٠ يوم", "Over 60 days") };
        Side.SelectedIndex = Bucket.SelectedIndex = 0;
        Hint.Text = T("العمر من تاريخ الفاتورة. التأخير من تاريخ الاستحقاق فقط. الشرطة تعني إن التاريخ مش مسجّل. الأرصدة الافتتاحية والدفعات غير الموزعة خارج التقرير.",
            "Age starts on the invoice date. Overdue days require a recorded due date. A dash means no due date. Excludes opening balances and unallocated payments.");
        var headers = Loc.Instance.IsArabic ? new[] { "الحساب", "الفاتورة", "التاريخ", "العمر باليوم", "الاستحقاق", "أيام التأخير", "المتبقي" }
            : new[] { "Account", "Invoice", "Issued", "Age (days)", "Due", "Days late", "Balance" };
        for (var i = 0; i < headers.Length; i++) Invoices.Columns[i].Header = headers[i];
        Loaded += async (_, _) => await RunAsync(true, true);
        Closing += (_, e) => e.Cancel = busy;
    }

    private void RangeChanged(object sender, RoutedEventArgs e)
    {
        if (Results != null) Results.Visibility = Visibility.Collapsed;
    }

    private async void Calculate_Click(object sender, RoutedEventArgs e) => await RunAsync(true, false);
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RunAsync(false, true);

    private async Task RunAsync(bool earnings, bool aging)
    {
        if (busy) return;
        busy = true;
        Tabs.IsEnabled = false;
        Error.Text = "";
        try
        {
            if (earnings)
            {
                Results.Visibility = Visibility.Collapsed;
                if (From.SelectedDate is not DateTime start || To.SelectedDate is not DateTime end || start > end)
                {
                    Error.Text = T("راجع تاريخ البداية والنهاية.", "Check both dates.");
                    return;
                }
                var report = await service.EarningsAsync(start, end);
                Net.Text = report.Net?.ToString("N2") ?? "—";
                Breakdown.ItemsSource = new Metric[]
                {
                    new(T("المبيعات", "Sales"), report.Sales.ToString("N2")),
                    new(T("المرتجعات", "Returns"), report.Returns.ToString("N2")),
                    new(T("صافي المبيعات", "Net sales"), report.NetSales.ToString("N2")),
                    new(T("تكلفة البضاعة المباعة المعروفة", "Known cost of goods sold"), report.Cost.ToString("N2")),
                    new(T("الضريبة المشمولة", "Included sales tax"), report.IncludedTax.ToString("N2")),
                    new(T("مجمل الربح", "Gross profit"), report.Gross?.ToString("N2") ?? "—"),
                    new(T("المصروفات", "Expenses"), report.Expenses.ToString("N2")),
                    new(T("هالك المخزون", "Inventory write-offs"), report.WriteOffs.ToString("N2"))
                };
                Note.Text = report.MissingCosts > 0
                    ? T($"الربح غير متاح لأن تكلفة {report.MissingCosts} بند غير مسجلة.", $"Profit unavailable for {report.MissingCosts} lines with missing costs.")
                    : T("التكلفة وقت البيع بالوحدة الأساسية. المرتجع السليم يرجّع تكلفته للمخزون والتالف يفضل ضمن التكلفة.",
                        "Uses base-unit cost at sale. Resalable returns restore inventory cost. Damaged items remain in cost of sales.");
                Results.Visibility = Visibility.Visible;
            }
            if (aging)
            {
                Invoices.ItemsSource = null;
                Summary.Text = "";
                debts = [];
                debts = await service.OpenInvoicesAsync(Loc.Instance.IsArabic);
                RenderDebts();
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Loading business reports failed");
            Error.Text = T("تعذّر تحميل التقرير. راجع الاتصال وصلاحيات الحساب.", "Could not load report. Check connection and permissions.");
        }
        finally { busy = false; Tabs.IsEnabled = true; }
    }

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) RenderDebts();
    }

    private void RenderDebts()
    {
        var rows = debts.Where(d => d.Supplier == (Side.SelectedIndex == 1) && (Late.IsChecked != true || d.Overdue > 0))
            .Where(d => Bucket.SelectedIndex switch { 1 => d.Age <= 30, 2 => d.Age is > 30 and <= 60, 3 => d.Age > 60, _ => true }).ToList();
        Invoices.ItemsSource = rows;
        var total = rows.Sum(d => d.Balance);
        var late = rows.Where(d => d.Overdue > 0).Sum(d => d.Balance);
        Summary.Text = T($"الفواتير {rows.Count}   •   المتبقي {total:N2}   •   منه متأخر {late:N2}",
            $"Invoices {rows.Count}   •   Outstanding {total:N2}   •   Overdue {late:N2}");
    }
}
