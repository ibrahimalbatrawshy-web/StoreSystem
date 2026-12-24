using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.DTOs;

namespace StoreManagement.Desktop.Services;

public sealed class ReceiptPrintService
{
    internal static FlowDocument CreateReceipt(PostedSaleDto sale, bool isReprint)
    {
        var isAr = Loc.Instance.IsArabic;
        var doc = new FlowDocument
        {
            PageWidth = 300,
            PagePadding = new Thickness(12),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            FlowDirection = isAr ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };

        var header = new Paragraph
        {
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8)
        };
        header.Inlines.Add(new InlineUIContainer(Brand.Logo(98)));
        header.Inlines.Add(new LineBreak());
        if (sale.Profile?.Name is {Length:>0} title)
            header.Inlines.Add(new Run(title+"\n") { FontSize = 15, FontWeight = FontWeights.Bold });
        if (isReprint) header.Inlines.Add(new Run(Loc.Instance["HistoryReceiptCopy"] + "\n"));
        header.Inlines.Add(new Run($"{(isAr ? "فاتورة رقم:" : "Invoice:")} {sale.InvoiceNumber}\n"));
        if (!string.IsNullOrWhiteSpace(sale.Seller))
            header.Inlines.Add(new Run($"{(isAr ? "البائع" : "Seller")}  {sale.Seller}\n"));
        header.Inlines.Add(new Run($"{sale.InvoiceDateUtc.ToLocalTime():yyyy-MM-dd HH:mm}\n"));
        if (!string.IsNullOrWhiteSpace(sale.CustomerName))
            header.Inlines.Add(new Run($"{(isAr ? "العميل:" : "Customer:")} {sale.CustomerName}\n"));
        header.Inlines.Add(new Run($"{(isAr ? "الدفع:" : "Payment:")} {sale.PaymentMethodName}"));
        doc.Blocks.Add(header);

        var table = new Table { CellSpacing = 2 };
        table.Columns.Add(new TableColumn { Width = GridLength.Auto });
        table.Columns.Add(new TableColumn { Width = new GridLength(45) });
        table.Columns.Add(new TableColumn { Width = new GridLength(50) });
        table.Columns.Add(new TableColumn { Width = new GridLength(55) });

        var group = new TableRowGroup();
        var headRow = new TableRow { FontWeight = FontWeights.Bold };
        headRow.Cells.Add(new TableCell(new Paragraph(new Run(isAr ? "الصنف" : "Item"))));
        headRow.Cells.Add(new TableCell(new Paragraph(new Run(isAr ? "كمية" : "Qty"))));
        headRow.Cells.Add(new TableCell(new Paragraph(new Run(isAr ? "سعر" : "Price"))));
        headRow.Cells.Add(new TableCell(new Paragraph(new Run(isAr ? "إجمالي" : "Total"))));
        group.Rows.Add(headRow);

        foreach (var item in sale.Items)
        {
            var row = new TableRow();
            row.Cells.Add(new TableCell(new Paragraph(new Run(item.ProductName))));
            row.Cells.Add(new TableCell(new Paragraph(new Run($"{item.Quantity:N2}"))));
            row.Cells.Add(new TableCell(new Paragraph(new Run($"{item.UnitPrice:N2}"))));
            row.Cells.Add(new TableCell(new Paragraph(new Run($"{item.LineTotal:N2}"))));
            group.Rows.Add(row);
        }

        table.RowGroups.Add(group);
        doc.Blocks.Add(table);

        var footer = new Paragraph
        {
            Margin = new Thickness(0, 10, 0, 0),
            FontWeight = FontWeights.SemiBold
        };
        footer.Inlines.Add(new Run($"----------------------------------------\n"));
        footer.Inlines.Add(new Run($"{(isAr ? "الإجمالي:" : "Grand Total:")} {sale.GrandTotal:N2}\n") { FontSize = 13, FontWeight = FontWeights.Bold });
        footer.Inlines.Add(new Run($"{(isAr ? "المدفوع:" : "Paid:")} {sale.PaidTotal:N2}\n"));
        if (sale.Profile is {Rate:>0} profile)
            footer.Inlines.Add(new Run($"{(isAr?"ضريبة مشمولة":"Included tax")} {profile.Rate}%   {profile.Included(sale.GrandTotal):N2}\n"));
        if (sale.GrandTotal > sale.PaidTotal)
            footer.Inlines.Add(new Run($"{(isAr ? "المتبقي وقت البيع:" : "Due at checkout:")} {sale.GrandTotal - sale.PaidTotal:N2}\n"));
        if (sale.ChangeAmount > 0)
            footer.Inlines.Add(new Run($"{(isAr ? "الباقي:" : "Change:")} {sale.ChangeAmount:N2}\n"));
        footer.Inlines.Add(new Run(isAr ? "\nشكراً لتعاملكم معنا" : "\nThank you for shopping with us!"));
        doc.Blocks.Add(footer);

        return doc;
    }

    public bool PrintSaleReceipt(PostedSaleDto sale, bool showPrintDialog = true, bool isReprint = false)
    {
        var doc = CreateReceipt(sale, isReprint);
        if (!showPrintDialog) return true;

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() == true)
        {
            doc.PageWidth = Math.Min(doc.PageWidth, dialog.PrintableAreaWidth);
            IDocumentPaginatorSource idpSource = doc;
            dialog.PrintDocument(idpSource.DocumentPaginator, $"Dokkanji-Receipt-{sale.InvoiceNumber}");
            return true;
        }
        return false;
    }
}
