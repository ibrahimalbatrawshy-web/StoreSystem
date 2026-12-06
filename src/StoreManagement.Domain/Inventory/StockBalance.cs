using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Inventory;

public sealed class StockBalance
{
    private StockBalance() { }

    public StockBalance(long warehouseId, long productId)
    {
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
        if (productId <= 0) throw new ArgumentOutOfRangeException(nameof(productId));
        WarehouseId = warehouseId;
        ProductId = productId;
    }

    public long WarehouseId { get; private set; }
    public long ProductId { get; private set; }
    public decimal QuantityBase { get; private set; }
    public decimal ReservedBase { get; private set; }
    public decimal AverageCostBase { get; private set; }
    public DateTime? LastMovementAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public decimal AvailableBase => QuantityBase - ReservedBase;

    public void ApplyMovement(decimal quantityBase, decimal? unitCostBase, bool allowNegativeStock, DateTime movementAtUtc)
    {
        if (quantityBase == 0) throw new ArgumentOutOfRangeException(nameof(quantityBase));
        if (unitCostBase is < 0) throw new ArgumentOutOfRangeException(nameof(unitCostBase));
        var newQuantity = QuantityBase + quantityBase;
        if (!allowNegativeStock && newQuantity < 0) throw new InvalidOperationException("Insufficient stock.");
        if (quantityBase > 0 && unitCostBase.HasValue)
        {
            var oldValue = QuantityBase * AverageCostBase;
            var newValue = quantityBase * unitCostBase.Value;
            AverageCostBase = newQuantity == 0 ? 0 : (oldValue + newValue) / newQuantity;
        }
        QuantityBase = newQuantity;
        LastMovementAtUtc = movementAtUtc;
    }
}
