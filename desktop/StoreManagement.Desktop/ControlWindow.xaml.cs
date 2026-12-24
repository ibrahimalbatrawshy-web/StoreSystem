using System.Windows;
using System.Windows.Controls;
using StoreManagement.Desktop.Localization;
using StoreManagement.Domain;
using StoreManagement.Persistence.Application.Services;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Desktop;

public partial class ControlWindow : Window
{
    private readonly ControlService service;
    private readonly StaffService staff;
    private long revision;
    private List<ReceiptLot> lots=[];
    private bool loading;
    private int query;
    private static string T(string ar,string en)=>Loc.Instance.IsArabic?ar:en;

    public ControlWindow(ControlService control, StaffService team)
    {
        service=control;
        staff=team;
        InitializeComponent();
        MaxHeight=SystemParameters.WorkArea.Height-24;
        MaxWidth=SystemParameters.WorkArea.Width-24;
        FlowDirection=Loc.Instance.FlowDirection;
        Title=T("إدارة النشاط","Store controls");
        Sites.Header=T("المخازن","Warehouses");
        Add.Content=T("إضافة مخزن","Add warehouse");
        FromLabel.Text=T("من مخزن","From");
        ToLabel.Text=T("إلى مخزن","To");
        ProductLabel.Text=T("بحث بالاسم أو الكود أو التشغيلة • اختار السطر المراد نقله","Search name, SKU or batch and select a line");
        QtyLabel.Text=T("الكمية بالوحدة الأساسية","Base quantity");
        Move.Content=T("تحويل المخزون","Move stock");
        Business.Header=T("النشاط والضريبة","Business and tax");
        BusinessLabel.Text=T("اسم النشاط على الإيصال","Business on receipt");
        RateLabel.Text=T("نسبة الضريبة المشمولة %","Included tax %");
        Hint.Text=T("السعر شامل الضريبة. التغيير على الإيصالات الجديدة فقط. اكتب صفر لإيقاف الضريبة.","Prices include tax. Changes apply to new receipts only. Enter zero to disable.");
        SaveProfile.Content=T("حفظ الإعدادات","Save settings");
        Rules.Header=T("صلاحيات الموظفين","Permissions");
        RuleHint.Text=T("شيل العلامة لمنع العملية. صلاحيات الدور الأساسي هي الحد الأقصى.","Uncheck to restrict. The role sets the maximum permissions.");
        SaveRules.Content=T("حفظ الصلاحيات","Save permissions");
        PeriodTab.Header=T("إقفال الفترات","Period close");
        End.Content=T("إقفال الفترة وحفظ الأرصدة","Close period and save balances");
        if(!service.Owner) AddPanel.Visibility=Business.Visibility=Rules.Visibility=PeriodTab.Visibility=Visibility.Collapsed;
        Loaded+=async (_,_)=>await Run(null);
    }

    private async Task Run(Func<Task>? command)
    {
        if(loading)return;
        loading=true;
        Tabs.IsEnabled=false;
        Status.Text="";
        try
        {
            if(command!=null) await command();
            var data=await service.ReadAsync();
            revision=data.Revision;
            var from=(From.SelectedItem as Depot)?.Id;
            From.ItemsSource=data.Warehouses;
            From.SelectedItem=data.Warehouses.FirstOrDefault(w=>w.Id==from)??data.Warehouses.FirstOrDefault();
            Transfers.ItemsSource=data.Transfers;
            await LoadLots();
            if(service.Owner)
            {
                Shop.Text=data.Profile.Name;
                Rate.Text=data.Profile.Rate.ToString("0.##");
                var selected=(People.SelectedItem as StaffRow)?.Id;
                var employees=(await staff.ListAsync()).Where(s=>s.Editable).ToArray();
                People.ItemsSource=employees;
                People.SelectedItem=employees.FirstOrDefault(s=>s.Id==selected)??employees.FirstOrDefault();
                await LoadRules();
                Periods.ItemsSource=data.Periods.Select(p=>new Statement(p)).ToList();
                Periods.SelectedIndex=0;
            }
            Qty.Clear();
            NewSite.Clear();
            if(command!=null) Status.Text=T("تم الحفظ","Saved");
        }
        catch(Exception ex)
        {
            Status.Text=ex.Message=="OpenShift"?T("اقفل كل الورديات الأول.","Close all shifts first."):
                ex is Persistence.Common.Exceptions.UnauthorizedActionException ? T("العملية دي غير متاحة لحسابك.","Action not allowed."):
                T("تعذر إتمام العملية. راجع المدخلات والرصيد وافتح الشاشة تاني لتحديث البيانات.","Check inputs and stock. Reopen to refresh current values.");
        }
        finally { Tabs.IsEnabled=true; loading=false; }
    }
    private async Task LoadLots()
    {
        var version=++query;
        lots=[];Filter();
        if(From.SelectedItem is not Depot warehouse)return;
        To.ItemsSource=From.Items.Cast<Depot>().Where(w=>w.Id!=warehouse.Id).ToArray();
        To.SelectedIndex=0;
        var found=await service.LotsAsync(warehouse.Id);
        if(version!=query)return;
        lots=found;Filter();
    }
    private async void SiteChanged(object s,SelectionChangedEventArgs e)
    {
        if(loading)return;
        try { await LoadLots(); } catch { Status.Text=T("تعذر تحميل المخزن","Warehouse unavailable"); }
    }
    private record Row(ReceiptLot Item)
    {
        public string Label=>$"{Item.Sku} • {Item.Product} • {Item.Available:0.###} • {Item.Batch} {Item.Expiry:yyyy-MM-dd} • {Item.Reference}";
    }
    private record Statement(PeriodEnd Period)
    {
        public string Label=>$"{Period.At.LocalDateTime:yyyy-MM-dd HH:mm:ss} • {T("صافي البيع","Net sales")} {Period.NetSales:N2} • {T("الضريبة","Tax")} {Period.Tax:N2}";
    }
    private void Filter()
    {
        Lots.ItemsSource=lots.Select(l=>new Row(l)).Where(l=>l.Label.Contains(Search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        Lots.SelectedIndex=0;
    }
    private void SearchChanged(object s,TextChangedEventArgs e){if(IsLoaded) Filter();}
    private async void AddClick(object s,RoutedEventArgs e)=>await Run(()=>service.AddAsync(NewSite.Text,revision));
    private bool Confirm(string text)=>MessageBox.Show(this,text,Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    private async void MoveClick(object s,RoutedEventArgs e)
    {
        if(From.SelectedItem is not Depot from || To.SelectedItem is not Depot to || Lots.SelectedItem is not Row row ||
            !decimal.TryParse(Qty.Text,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.CurrentCulture,out var n) || n<=0 || n>row.Item.Available)
        {Status.Text=T("راجع المخزن والكمية والصنف.","Check warehouse, quantity and product.");return;}
        if(Confirm($"{row.Item.Product} × {n} • {from.Name} → {to.Name}"))
            await Run(()=>service.TransferAsync(from.Id,to.Id,row.Item,n,revision));
    }
    private async void ProfileClick(object s,RoutedEventArgs e)=>await Run(()=>service.ProfileAsync(
        new StoreProfile(Shop.Text.Trim(),decimal.Parse(Rate.Text,System.Globalization.NumberStyles.AllowDecimalPoint)),revision));
    private async Task LoadRules()
    {
        Checks.Children.Clear();SaveRules.IsEnabled=false;
        if(People.SelectedItem is not StaffRow person)return;
        var blocked=await service.BlockedAsync(person.Id);
        if(!ReferenceEquals(People.SelectedItem,person))return;
        string[] labels=[T("البيع","Sale"),T("مرتجع البيع","Returns"),T("تعديل الأصناف","Products"),T("المشتريات","Purchases"),
            T("الجرد والهالك ومرتجع المورد","Count, loss, supplier returns"),T("إدارة الخزنة","Drawer"),T("حسابات الآجل","Accounts"),T("نقل المخزون","Transfers")];
        foreach(var (key,i) in Restrictions.Actions.Select((key,i)=>(key,i)))
            if(person.Role==AppRole.Manager || key=="sale")
                Checks.Children.Add(new CheckBox{Content=labels[i],Tag=key,IsChecked=!blocked.Contains(key),Margin=new Thickness(10)});
        SaveRules.IsEnabled=true;
    }
    private async void PersonChanged(object s,SelectionChangedEventArgs e)
    {
        if(loading)return;
        try {await LoadRules();} catch {Status.Text=T("تعذر تحميل الصلاحيات","Unable to read permissions");}
    }
    private async void RulesClick(object s,RoutedEventArgs e)
    {
        if(People.SelectedItem is StaffRow person)
            await Run(()=>service.RulesAsync(person.Id,Checks.Children.OfType<CheckBox>().Where(c=>c.IsChecked!=true).Select(c=>(string)c.Tag).ToArray(),revision));
    }
    private void PeriodChanged(object s,SelectionChangedEventArgs e)
    {
        if(Periods.SelectedItem is Statement row)
            Carry.ItemsSource=row.Period.Balances.Select(b=>$"{b.Name} • {(b.Supplier?T("عليك","Payable"):T("ليك","Receivable"))} {b.Balance:N2}").ToList();
    }
    private async void EndClick(object s,RoutedEventArgs e)
    {
        if(Confirm(T("إقفال الفترة نهائيًا وترحيل الأرصدة؟ أي مرتجع لاحق هيتحسب في الفترة الجديدة.","Close permanently and carry balances? Later refunds count in the next period.")))
            await Run(()=>service.CloseAsync(revision));
    }
}
