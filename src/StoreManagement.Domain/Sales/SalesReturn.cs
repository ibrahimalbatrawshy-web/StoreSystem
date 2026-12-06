using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Sales;

public sealed class SalesReturn : Entity
{
    private SalesReturn() { }
    public SalesReturn(string returnNumber, long warehouseId, long? customerId = null, long? originalSalesInvoiceId = null)
    {
        ReturnNumber = Require(returnNumber, nameof(returnNumber), 50); if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId)); WarehouseId = warehouseId; CustomerId = customerId; OriginalSalesInvoiceId = originalSalesInvoiceId; Status = SalesDocumentStatus.Draft;
    }
    public string ReturnNumber { get; private set; } = null!;
    public long? CustomerId { get; private set; }
    public long WarehouseId { get; private set; }
    public long? OriginalSalesInvoiceId { get; private set; }
    public SalesDocumentStatus Status { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public ICollection<SalesReturnLine> Lines { get; } = new List<SalesReturnLine>();
    public void AddLine(long productId, long productUnitId, decimal quantity, decimal quantityBase, decimal unitPrice, decimal taxRate, SalesReturnCondition condition, decimal? costAtReturn = null)
    {
        if (Status != SalesDocumentStatus.Draft) throw new InvalidOperationException("Only draft returns can be edited."); if (productId <= 0 || productUnitId <= 0) throw new ArgumentOutOfRangeException(nameof(productId)); if (quantity <= 0 || quantityBase <= 0) throw new ArgumentOutOfRangeException(nameof(quantity)); if (unitPrice < 0 || taxRate is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(unitPrice));
        Lines.Add(new SalesReturnLine(productId, productUnitId, quantity, quantityBase, unitPrice, taxRate, condition, costAtReturn)); RecalculateTotals();
    }
    public void Post()
    {
        if (Status != SalesDocumentStatus.Draft) throw new InvalidOperationException("Only draft returns can be posted."); if (Lines.Count == 0) throw new InvalidOperationException("A sales return must contain at least one line."); Status = SalesDocumentStatus.Posted;
    }
    private void RecalculateTotals() { Subtotal = Lines.Sum(x => x.GrossAmount); TaxTotal = Lines.Sum(x => x.TaxAmount); GrandTotal = Lines.Sum(x => x.LineTotal); }
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}

public sealed class SalesReturnLine
{
    private SalesReturnLine() { }
    internal SalesReturnLine(long productId, long productUnitId, decimal quantity, decimal quantityBase, decimal unitPrice, decimal taxRate, SalesReturnCondition condition, decimal? costAtReturn) { ProductId = productId; ProductUnitId = productUnitId; Quantity = quantity; QuantityBase = quantityBase; UnitPriceSnapshot = unitPrice; TaxRateSnapshot = taxRate; GrossAmount = decimal.Round(quantity * unitPrice, 2); TaxAmount = decimal.Round(GrossAmount * taxRate / 100m, 2); LineTotal = GrossAmount + TaxAmount; ReturnCondition = condition; CostAtReturn = costAtReturn; }
    public long Id { get; private set; }
    public long SalesReturnId { get; private set; }
    public long ProductId { get; private set; }
    public long ProductUnitId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal QuantityBase { get; private set; }
    public decimal UnitPriceSnapshot { get; private set; }
    public decimal TaxRateSnapshot { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public SalesReturnCondition ReturnCondition { get; private set; }
    public decimal? CostAtReturn { get; private set; }
}
