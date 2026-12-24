using System.Windows;
using StoreManagement.Desktop.Localization;
using StoreManagement.Domain.Inventory;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class LotWindow : Window
{
    private readonly LotService service;
    private List<ReceiptLot> lots = [];
    public bool Changed { get; private set; }
    private static string T(string ar, string en) => Loc.Instance.IsArabic ? ar : en;
    private readonly StockAdjustmentReason?[] reasons = [null,StockAdjustmentReason.Damage,StockAdjustmentReason.Expiry,StockAdjustmentReason.Loss];

    public LotWindow(LotService service)
    {
        this.service = service;
        InitializeComponent();
        FlowDirection = Loc.Instance.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Heading.Text = Title = T("دفعات المخزون والمرتجعات","Stock lots and supplier returns");
        SearchLabel.Text = T("صنف، مورد، فاتورة أو تشغيلة","Product, supplier, invoice or batch");
        QtyLabel.Text = T("الكمية بالوحدة الأساسية","Base quantity");
        NoteLabel.Text = T("ملاحظة","Note");
        Post.Content = T("مراجعة الخصم","Review");
        string[] headers = Loc.Instance.IsArabic ? ["الكود","الصنف","المورد","الفاتورة","التشغيلة","الصلاحية","التعبئة","المتاح"] :
            ["SKU","Product","Supplier","Invoice","Batch","Expiry","Pack","Available"];
        for(int i=0;i<headers.Length;i++) Rows.Columns[i].Header=headers[i];
        Kind.ItemsSource = new[]{T("مرتجع للمورد","Supplier return"),T("تالف","Damaged"),T("منتهي","Expired"),T("فاقد","Lost")};
        Kind.SelectedIndex=0;
        Loaded += async (_,_) => await Reload();
    }

    private async Task Reload()
    {
        Form.IsEnabled=false;
        try
        {
            lots=await service.ReadAsync();
            Alerts.Content=T("منتهي أو خلال ٣٠ يوم","Expired or within 30 days") + $" ({lots.Count(l=>l.Alert)})";
            Rows.ItemsSource=null;
            Qty.Clear(); Note.Clear();
            ApplyFilter();
        }
        catch(Exception) { Status.Text=T("تعذر تحميل الأرصدة. اقفل الشاشة وأعد المحاولة.","Unable to load stock. Close and retry."); Post.IsEnabled=false; }
        finally { Form.IsEnabled=true; }
    }

    private void Filter(object sender,RoutedEventArgs args) => ApplyFilter();
    private void ApplyFilter()
    {
        if(!IsLoaded) return;
        Rows.ItemsSource=lots.Where(l=>(Alerts.IsChecked!=true || l.Alert) &&
            $"{l.Product} {l.Sku} {l.Reference} {l.Supplier} {l.Batch}".Contains(Search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
        UpdatePreview();
    }
    private void Preview(object sender,RoutedEventArgs args) { if(IsLoaded) UpdatePreview(); }
    private void UpdatePreview()
    {
        Post.IsEnabled=false;
        Status.Text=T("اختار دفعة وحدد الكمية. الأحمر منتهي والبرتقالي قرب انتهاء الصلاحية.","Choose a lot and quantity. Red indicates expired, orange expires soon.");
        if(Rows.SelectedItem is not ReceiptLot lot || Kind.SelectedIndex<0) return;
        var refund=Kind.SelectedIndex==0;
        if(refund && lot.LineId==0) { Status.Text=T("المرتجع محتاج فاتورة شراء أصلية.","Returns require an original receipt."); return; }
        Status.Text=$"{lot.Product} • {lot.Reference} • {lot.Batch} • {lot.Available:0.###}";
        if(refund && lot.Pack>1) Status.Text+=T(" • رجّع عبوة كاملة بمضاعفات "," • Whole packs only, multiple of ")+lot.Pack.ToString("0.###");
        if(!decimal.TryParse(Qty.Text,out var qty) || qty<=0 || qty>lot.Available ||
            decimal.Round(qty,Math.Min(lot.Scale,3))!=qty || refund && lot.Pack>1 && qty%lot.Pack!=0) return;
        var value=refund ? lot.Value(qty) : decimal.Round(qty * lot.AverageCost, 2);
        Status.Text+=$"  × {qty:0.###} • "+(refund ?
            T("خصم من المستحق","Reduce payable")+$" {Math.Min(value,lot.Due):N2} • "+T("استرداد نقدي","Cash received")+$" {Math.Max(0,value-lot.Due):N2}" :
            T("قيمة الهالك","Loss")+$" {value:N2}");
        Post.IsEnabled=true;
    }
    private async void Submit(object sender,RoutedEventArgs args)
    {
        if(!Post.IsEnabled || Rows.SelectedItem is not ReceiptLot lot || !decimal.TryParse(Qty.Text,out var qty)) return;
        if(MessageBox.Show(this,Status.Text,Kind.Text,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        Form.IsEnabled=false;
        try
        {
            await service.PostAsync(lot,qty,reasons[Kind.SelectedIndex],Note.Text.Trim());
            Changed=true;
            await Reload();
        }
        catch(Exception ex)
        {
            Status.Text=ex.Message=="ReceiptShift" ? T("افتح الوردية لاستلام النقدية.","Open a shift for the cash refund.") :
                T("لم يتم تأكيد الحركة. أعد فتح الشاشة وراجع الرصيد والكمية.","Not confirmed. Reopen and check stock and quantity.");
            Post.IsEnabled=false;
        }
        finally { Form.IsEnabled=true; }
    }
}
