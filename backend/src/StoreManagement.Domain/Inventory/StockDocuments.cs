using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Inventory;

public sealed class StockAdjustmentDocument : Entity
{
    private StockAdjustmentDocument() { }

    public StockAdjustmentDocument(string documentNumber, long warehouseId, StockAdjustmentReason reasonCode, string? notes = null)
    {
        DocumentNumber = Require(documentNumber, nameof(documentNumber), 40);
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        WarehouseId = warehouseId; ReasonCode = reasonCode; Notes = notes; Status = InventoryDocumentStatus.Draft;
    }

    public string DocumentNumber { get; private set; } = null!;
    public long WarehouseId { get; private set; }
    public StockAdjustmentReason ReasonCode { get; private set; }
    public InventoryDocumentStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public DateTime? PostedAtUtc { get; private set; }
    public ICollection<StockAdjustmentLine> Lines { get; } = new List<StockAdjustmentLine>();

    public void AddLine(long productId, decimal quantityDeltaBase, decimal? unitCostBase = null, string? reason = null)
    {
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (quantityDeltaBase == 0) throw new ArgumentOutOfRangeException(nameof(quantityDeltaBase));
        if (unitCostBase is < 0) throw new ArgumentOutOfRangeException(nameof(unitCostBase));
        if (Lines.Any(x => x.ProductId == productId)) throw new InvalidOperationException("The product already exists on this document.");
        Lines.Add(new StockAdjustmentLine(productId, quantityDeltaBase, unitCostBase, reason));
    }

    public void Post()
    {
        if (Status != InventoryDocumentStatus.Draft) throw new InvalidOperationException("Only draft adjustments can be posted.");
        if (Lines.Count == 0) throw new InvalidOperationException("An adjustment must contain at least one line.");
        Status = InventoryDocumentStatus.Posted; PostedAtUtc = DateTime.UtcNow;
    }

    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}

public sealed class StockAdjustmentLine
{
    private StockAdjustmentLine() { }
    internal StockAdjustmentLine(long productId, decimal quantityDeltaBase, decimal? unitCostBase, string? reason) { ProductId = productId; QuantityDeltaBase = quantityDeltaBase; UnitCostBase = unitCostBase; Reason = reason; }
    public long Id { get; private set; }
    public long StockAdjustmentDocumentId { get; private set; }
    public long ProductId { get; private set; }
    public decimal QuantityDeltaBase { get; private set; }
    public decimal? UnitCostBase { get; private set; }
    public string? Reason { get; private set; }
}

public sealed class StockCountDocument : Entity
{
    private StockCountDocument() { }
    public StockCountDocument(string documentNumber, long warehouseId, DateTime countDateUtc)
    {
        DocumentNumber = string.IsNullOrWhiteSpace(documentNumber) ? throw new ArgumentException("Value is required.", nameof(documentNumber)) : documentNumber.Trim();
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        WarehouseId = warehouseId; CountDateUtc = countDateUtc; Status = StockCountStatus.Draft;
    }
    public string DocumentNumber { get; private set; } = null!;
    public long WarehouseId { get; private set; }
    public DateTime CountDateUtc { get; private set; }
    public StockCountStatus Status { get; private set; }
    public ICollection<StockCountLine> Lines { get; } = new List<StockCountLine>();
    public void Post(long userId)
    {
        if (Status != StockCountStatus.Draft || Lines.Count == 0 || userId <= 0)
            throw new InvalidOperationException("Invalid stock count.");
        CreatedByUserId = userId;
        Status = StockCountStatus.Posted;
    }

    public void AddLine(long productId, decimal systemQuantityBase, decimal countedQuantityBase, decimal? unitCostBase = null)
    {
        if (Status != StockCountStatus.Draft) throw new InvalidOperationException("Count already posted.");
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (countedQuantityBase < 0) throw new ArgumentOutOfRangeException(nameof(countedQuantityBase));
        if (unitCostBase is < 0) throw new ArgumentOutOfRangeException(nameof(unitCostBase));
        if (Lines.Any(x => x.ProductId == productId)) throw new InvalidOperationException("The product already exists on this count.");
        Lines.Add(new StockCountLine(productId, systemQuantityBase, countedQuantityBase, unitCostBase));
    }
}

public sealed class StockCountLine
{
    private StockCountLine() { }
    internal StockCountLine(long productId, decimal systemQuantityBase, decimal countedQuantityBase, decimal? unitCostBase) { ProductId = productId; SystemQuantityBase = systemQuantityBase; CountedQuantityBase = countedQuantityBase; UnitCostBase = unitCostBase; }
    public long Id { get; private set; }
    public long StockCountDocumentId { get; private set; }
    public long ProductId { get; private set; }
    public decimal SystemQuantityBase { get; private set; }
    public decimal CountedQuantityBase { get; private set; }
    public decimal VarianceQuantityBase => CountedQuantityBase - SystemQuantityBase;
    public decimal? UnitCostBase { get; private set; }
}
