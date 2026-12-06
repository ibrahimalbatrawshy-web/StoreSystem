using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Purchasing;

public sealed class PurchaseReturn : Entity
{
    private PurchaseReturn() { }
    public PurchaseReturn(string returnNumber, Supplier supplier, long warehouseId, PurchaseInvoice? originalInvoice = null)
    {
        ReturnNumber = Require(returnNumber, nameof(returnNumber), 50); Supplier = supplier ?? throw new ArgumentNullException(nameof(supplier));
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        WarehouseId = warehouseId; OriginalPurchaseInvoice = originalInvoice; Status = PurchaseDocumentStatus.Draft;
    }
    public string ReturnNumber { get; private set; } = null!;
    public long SupplierId { get; private set; }
    public Supplier Supplier { get; private set; } = null!;
    public long WarehouseId { get; private set; }
    public long? OriginalPurchaseInvoiceId { get; private set; }
    public PurchaseInvoice? OriginalPurchaseInvoice { get; private set; }
    public PurchaseDocumentStatus Status { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public ICollection<PurchaseReturnLine> Lines { get; } = new List<PurchaseReturnLine>();
    public void AddLine(long productId, long productUnitId, decimal quantity, decimal quantityBase, decimal unitCost, decimal taxRate, ReturnCondition condition)
    {
        if (Status != PurchaseDocumentStatus.Draft) throw new InvalidOperationException("Only draft returns can be edited.");
        if (productId <= 0 || productUnitId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (quantity <= 0 || quantityBase <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (unitCost < 0 || taxRate is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(unitCost));
        var line = new PurchaseReturnLine(productId, productUnitId, quantity, quantityBase, unitCost, taxRate, condition); Lines.Add(line); RecalculateTotals();
    }
    public void Post()
    {
        if (Status != PurchaseDocumentStatus.Draft) throw new InvalidOperationException("Only draft returns can be posted.");
        if (Lines.Count == 0) throw new InvalidOperationException("A purchase return must contain at least one line.");
        Status = PurchaseDocumentStatus.Posted;
    }
    private void RecalculateTotals() { Subtotal = Lines.Sum(x => x.GrossAmount); TaxTotal = Lines.Sum(x => x.TaxAmount); GrandTotal = Lines.Sum(x => x.LineTotal); }
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}

public sealed class PurchaseReturnLine
{
    private PurchaseReturnLine() { }
    internal PurchaseReturnLine(long productId, long productUnitId, decimal quantity, decimal quantityBase, decimal unitCost, decimal taxRate, ReturnCondition condition) { ProductId = productId; ProductUnitId = productUnitId; Quantity = quantity; QuantityBase = quantityBase; UnitCostSnapshot = unitCost; TaxRateSnapshot = taxRate; GrossAmount = decimal.Round(quantity * unitCost, 2); TaxAmount = decimal.Round(GrossAmount * taxRate / 100m, 2); LineTotal = GrossAmount + TaxAmount; ReturnCondition = condition; }
    public long Id { get; private set; }
    public long PurchaseReturnId { get; private set; }
    public long ProductId { get; private set; }
    public long ProductUnitId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal QuantityBase { get; private set; }
    public decimal UnitCostSnapshot { get; private set; }
    public decimal TaxRateSnapshot { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public ReturnCondition ReturnCondition { get; private set; }
}
