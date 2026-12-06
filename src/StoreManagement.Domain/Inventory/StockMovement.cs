using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Inventory;

public sealed class StockMovement
{
    private StockMovement() { }

    public StockMovement(long warehouseId, long productId, StockMovementType movementType, decimal quantityBase, decimal quantityBeforeBase, decimal quantityAfterBase, decimal? unitCostBase, long sourceDocumentId, long? sourceLineId = null)
    {
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        if (quantityBase == 0) throw new ArgumentOutOfRangeException(nameof(quantityBase));
        if (quantityAfterBase != quantityBeforeBase + quantityBase) throw new ArgumentException("Movement quantities do not reconcile.", nameof(quantityAfterBase));
        if (unitCostBase is < 0) throw new ArgumentOutOfRangeException(nameof(unitCostBase));
        WarehouseId = warehouseId; ProductId = productId; MovementType = movementType; QuantityBase = quantityBase;
        QuantityBeforeBase = quantityBeforeBase; QuantityAfterBase = quantityAfterBase; UnitCostBase = unitCostBase;
        SourceDocumentId = sourceDocumentId; SourceLineId = sourceLineId; MovementAtUtc = DateTime.UtcNow;
    }

    public long Id { get; private set; }
    public long WarehouseId { get; private set; }
    public long ProductId { get; private set; }
    public StockMovementType MovementType { get; private set; }
    public decimal QuantityBase { get; private set; }
    public decimal QuantityBeforeBase { get; private set; }
    public decimal QuantityAfterBase { get; private set; }
    public decimal? UnitCostBase { get; private set; }
    public decimal? TotalCost { get; private set; }
    public short SourceDocumentType { get; private set; }
    public long SourceDocumentId { get; private set; }
    public long? SourceLineId { get; private set; }
    public DateTime MovementAtUtc { get; private set; }
    public long? ReversalOfMovementId { get; private set; }
}
