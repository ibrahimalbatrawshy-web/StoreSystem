using System.Windows;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Domain.Catalog;

namespace StoreManagement.Desktop;

public partial class OfferWindow : Window
{
    private readonly IProductService service;
    private readonly UnitOffer original;
    private static string T(string ar,string en) => Loc.Instance.IsArabic ? ar : en;
    public OfferWindow(IProductService service,UnitOffer original,string name)
    {
        InitializeComponent();
        this.service=service;
        this.original=original;
        MaxHeight=SystemParameters.WorkArea.Height-24;
        FlowDirection=Loc.Instance.FlowDirection;
        Title=T("الجملة والعروض والباركود","Wholesale, offers and barcodes");
        Product.Text=name;
        Retail.Text=T("القطاعي ","Retail ")+original.Retail.ToString("N2")+"  •  "+original.Primary;
        WholesaleLabel.Text=T("سعر الجملة للوحدة","Wholesale per unit");
        MinLabel.Text=T("أقل كمية للجملة","Minimum quantity");
        DiscountLabel.Text=T("خصم القطاعي %","Retail discount %");
        EndLabel.Text=T("آخر يوم للعرض","Offer through");
        Hint.Text=T("اترك سعر الجملة أو تاريخ الانتهاء فارغًا لو مش محتاجه. السعر الأقل بيتطبق من غير جمع الخصمين.","Leave wholesale or expiry blank if unused. The lower price applies without stacking.");
        CodesLabel.Text=T("باركودات إضافية لنفس الوحدة، افصل بفاصلة","Extra barcodes for this unit, comma separated");
        Save.Content=T("حفظ التعديلات","Save changes");
        Bulk.Text=original.Plan.Wholesale?.ToString("0.##") ?? "";
        Minimum.Text=original.Plan.Minimum.ToString();
        Discount.Text=original.Plan.Discount.ToString();
        Until.SelectedDate=original.Plan.Until?.ToDateTime(TimeOnly.MinValue);
        Codes.Text=string.Join(", ",original.Aliases);
    }
    private async void SaveClick(object sender,RoutedEventArgs e)
    {
        Save.IsEnabled=false;
        try
        {
            decimal? price=string.IsNullOrWhiteSpace(Bulk.Text)?null:decimal.Parse(Bulk.Text);
            var plan=new SellingPlan(price,int.Parse(Minimum.Text),int.Parse(Discount.Text),
                Until.SelectedDate is DateTime day ? DateOnly.FromDateTime(day) : null);
            await service.SaveOfferAsync(original,plan,Codes.Text.Split([',','،',' ',';','\n','\r'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries));
            DialogResult=true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException)
        {
            Error.Text=T("راجع السعر والكمية والخصم والتاريخ. الباركود من ٦ إلى ٢٠ رقم وغير مكرر.","Check prices, quantity, discount and date. Use unique 6–20 digit barcodes.");
        }
        catch { Error.Text=T("تعذر الحفظ. افتح الصنف تاني وراجع التعديلات.","Save failed. Reopen the product and review changes."); }
        finally { Save.IsEnabled=true; }
    }
}
