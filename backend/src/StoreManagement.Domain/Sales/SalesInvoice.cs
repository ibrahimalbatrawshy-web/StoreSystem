using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Sales;

public sealed class SalesInvoice : Entity
{
    private SalesInvoice() { }

    public SalesInvoice(string invoiceNumber, long warehouseId, PriceType priceType, DateTime invoiceDateUtc, long? customerId = null, long? cashSessionId = null)
    {
        InvoiceNumber = Require(invoiceNumber, nameof(invoiceNumber), 50); PriceType = priceType ?? throw new ArgumentNullException(nameof(priceType));
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        WarehouseId = warehouseId; InvoiceDateUtc = invoiceDateUtc; CustomerId = customerId; CashSessionId = cashSessionId; Status = SalesDocumentStatus.Draft;
    }

    public string InvoiceNumber { get; private set; } = null!;
    public long? CustomerId { get; private set; }
    public long WarehouseId { get; private set; }
    public long? CashSessionId { get; private set; }
    public long PriceTypeId { get; private set; }
    public PriceType PriceType { get; private set; } = null!;
    public DateTime InvoiceDateUtc { get; private set; }
    public SalesDocumentStatus Status { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal TaxableTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public decimal PaidTotal { get; private set; }
    public decimal ChangeAmount { get; private set; }
    public decimal BalanceDue => GrandTotal - PaidTotal;
    public ICollection<SalesInvoiceLine> Lines { get; } = new List<SalesInvoiceLine>();

    public SalesInvoiceLine AddLine(Product product, ProductUnit productUnit, decimal quantity, decimal unitPrice, decimal taxRate = 0, decimal discountAmount = 0, decimal? costAtSale = null, long? discountRuleId = null)
    {
        if (Status != SalesDocumentStatus.Draft) throw new InvalidOperationException("Only draft invoices can be edited.");
        ArgumentNullException.ThrowIfNull(product); ArgumentNullException.ThrowIfNull(productUnit);
        if (productUnit.Product != product) throw new ArgumentException("The product unit does not belong to the product.", nameof(productUnit));
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (unitPrice < 0) throw new ArgumentOutOfRangeException(nameof(unitPrice));
        if (taxRate is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(taxRate));
        if (discountAmount < 0) throw new ArgumentOutOfRangeException(nameof(discountAmount));
        if (costAtSale is < 0) throw new ArgumentOutOfRangeException(nameof(costAtSale));
        var line = new SalesInvoiceLine(product, productUnit, quantity, unitPrice, taxRate, discountAmount, costAtSale, discountRuleId); Lines.Add(line); RecalculateTotals(); return line;
    }

    public void RecordCashTender(decimal tender)
    {
        if (Status != SalesDocumentStatus.Posted || PaidTotal != 0m || tender < GrandTotal)
            throw new InvalidOperationException("Cash tender must cover a newly posted sale.");
        ChangeAmount = tender - GrandTotal;
        PaidTotal = GrandTotal;
    }

    public void AddPayment(decimal amount)
    {
        if (Status != SalesDocumentStatus.Draft && Status != SalesDocumentStatus.Posted) throw new InvalidOperationException("The invoice cannot receive payments in its current state.");
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        PaidTotal += amount;
        if (PaidTotal > GrandTotal) ChangeAmount = PaidTotal - GrandTotal;
    }

    public void Post()
    {
        if (Status != SalesDocumentStatus.Draft) throw new InvalidOperationException("Only draft invoices can be posted.");
        if (Lines.Count == 0) throw new InvalidOperationException("A sales invoice must contain at least one line.");
        Status = SalesDocumentStatus.Posted;
    }

    private void RecalculateTotals()
    {
        Subtotal = Lines.Sum(x => x.GrossAmount); DiscountTotal = Lines.Sum(x => x.DiscountAmount); TaxableTotal = Lines.Sum(x => x.TaxableAmount); TaxTotal = Lines.Sum(x => x.TaxAmount); GrandTotal = Lines.Sum(x => x.LineTotal);
    }
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}

public sealed class SalesInvoiceLine
{
    private SalesInvoiceLine() { }
    internal SalesInvoiceLine(Product product, ProductUnit productUnit, decimal quantity, decimal unitPrice, decimal taxRate, decimal discountAmount, decimal? costAtSale, long? discountRuleId)
    {
        Product = product; ProductUnit = productUnit; ProductNameSnapshot = product.Name; UnitNameSnapshot = productUnit.Unit.Name; Quantity = quantity; ConversionToBaseSnapshot = productUnit.ConversionToBase; QuantityBase = quantity * ConversionToBaseSnapshot; UnitPrice = unitPrice; GrossAmount = decimal.Round(quantity * unitPrice, 2); DiscountAmount = decimal.Round(discountAmount, 2); TaxableAmount = GrossAmount - DiscountAmount; TaxRateSnapshot = taxRate; TaxAmount = decimal.Round(TaxableAmount * taxRate / 100m, 2); LineTotal = TaxableAmount + TaxAmount; CostAtSale = costAtSale; DiscountRuleId = discountRuleId;
    }
    public long Id { get; private set; }
    public long SalesInvoiceId { get; private set; }
    public long ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public long ProductUnitId { get; private set; }
    public ProductUnit ProductUnit { get; private set; } = null!;
    public string ProductNameSnapshot { get; private set; } = null!;
    public string UnitNameSnapshot { get; private set; } = null!;
    public decimal Quantity { get; private set; }
    public decimal ConversionToBaseSnapshot { get; private set; }
    public decimal QuantityBase { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal TaxableAmount { get; private set; }
    public decimal TaxRateSnapshot { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public decimal? CostAtSale { get; private set; }
    public long? DiscountRuleId { get; private set; }
}
