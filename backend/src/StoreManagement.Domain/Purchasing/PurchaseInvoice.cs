using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Purchasing;

public sealed class PurchaseInvoice : Entity
{
    private PurchaseInvoice() { }
    public PurchaseInvoice(string invoiceNumber, Supplier supplier, long warehouseId, DateTime invoiceDateUtc, DateTime? dueDateUtc = null)
    {
        InvoiceNumber = Require(invoiceNumber, nameof(invoiceNumber), 50); Supplier = supplier ?? throw new ArgumentNullException(nameof(supplier));
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        WarehouseId = warehouseId; InvoiceDateUtc = invoiceDateUtc; DueDateUtc = dueDateUtc; Status = PurchaseDocumentStatus.Draft;
    }
    public string InvoiceNumber { get; private set; } = null!;
    public long SupplierId { get; private set; }
    public Supplier Supplier { get; private set; } = null!;
    public long WarehouseId { get; private set; }
    public DateTime InvoiceDateUtc { get; private set; }
    public DateTime? DueDateUtc { get; private set; }
    public PurchaseDocumentStatus Status { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public decimal PaidTotal { get; private set; }
    public decimal BalanceDue => GrandTotal - PaidTotal;
    public ICollection<PurchaseInvoiceLine> Lines { get; } = new List<PurchaseInvoiceLine>();

    public PurchaseInvoiceLine AddLine(Product product, ProductUnit productUnit, decimal quantity, decimal unitCost, decimal taxRate = 0, decimal discountAmount = 0, string? batchNumber = null, DateTime? expiryDate = null, int pack = 1)
    {
        if (Status != PurchaseDocumentStatus.Draft) throw new InvalidOperationException("Only draft invoices can be edited.");
        ArgumentNullException.ThrowIfNull(product); ArgumentNullException.ThrowIfNull(productUnit);
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (unitCost < 0) throw new ArgumentOutOfRangeException(nameof(unitCost));
        if (taxRate is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(taxRate));
        if (discountAmount < 0) throw new ArgumentOutOfRangeException(nameof(discountAmount));
        if (productUnit.Product != product) throw new ArgumentException("The product unit does not belong to the product.", nameof(productUnit));
        if (pack is < 1 or > 10000 || (pack > 1 && (!productUnit.IsBaseUnit || quantity != decimal.Truncate(quantity))))
            throw new ArgumentOutOfRangeException(nameof(pack));
        var line = new PurchaseInvoiceLine(product, productUnit, quantity, unitCost, taxRate, discountAmount, batchNumber, expiryDate, pack);
        Lines.Add(line); RecalculateTotals(); return line;
    }

    public void Post()
    {
        if (Status != PurchaseDocumentStatus.Draft) throw new InvalidOperationException("Only draft invoices can be posted.");
        if (Lines.Count == 0) throw new InvalidOperationException("A purchase invoice must contain at least one line.");
        Status = PurchaseDocumentStatus.Posted;
    }

    public void RegisterPayment(decimal amount)
    {
        if (amount <= 0 || amount > BalanceDue) throw new ArgumentOutOfRangeException(nameof(amount));
        PaidTotal += amount;
    }

    private void RecalculateTotals()
    {
        Subtotal = Lines.Sum(x => x.GrossAmount); DiscountTotal = Lines.Sum(x => x.DiscountAmount); TaxTotal = Lines.Sum(x => x.TaxAmount); GrandTotal = Lines.Sum(x => x.LineTotal);
    }
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}

public sealed class PurchaseInvoiceLine
{
    private PurchaseInvoiceLine() { }
    internal PurchaseInvoiceLine(Product product, ProductUnit productUnit, decimal quantity, decimal unitCost, decimal taxRate, decimal discountAmount, string? batchNumber, DateTime? expiryDate, int pack)
    {
        Product = product; ProductUnit = productUnit; Quantity = quantity; ConversionToBaseSnapshot = productUnit.ConversionToBase * pack; QuantityBase = quantity * ConversionToBaseSnapshot; UnitCost = unitCost; GrossAmount = decimal.Round(quantity * unitCost, 2); DiscountAmount = decimal.Round(discountAmount, 2); TaxRateSnapshot = taxRate; TaxAmount = decimal.Round((GrossAmount - DiscountAmount) * taxRate / 100m, 2); LineTotal = GrossAmount - DiscountAmount + TaxAmount; BatchNumber = batchNumber; ExpiryDate = expiryDate;
    }
    public long Id { get; private set; }
    public long PurchaseInvoiceId { get; private set; }
    public long ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public long ProductUnitId { get; private set; }
    public ProductUnit ProductUnit { get; private set; } = null!;
    public decimal Quantity { get; private set; }
    public decimal ConversionToBaseSnapshot { get; private set; }
    public decimal QuantityBase { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal TaxRateSnapshot { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public string? BatchNumber { get; private set; }
    public DateTime? ExpiryDate { get; private set; }
}
