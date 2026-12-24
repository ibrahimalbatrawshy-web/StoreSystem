namespace StoreManagement.Domain.Inventory;

public enum StockMovementType : short
{
    PurchaseReceipt = 1,
    Sale = 2,
    SalesReturn = 3,
    PurchaseReturn = 4,
    Adjustment = 5,
    StockCountVariance = 6,
    Reversal = 7,
    Transfer = 8
}

public enum InventoryDocumentStatus : short
{
    Draft = 1,
    Posted = 2,
    Cancelled = 3,
    Voided = 4
}

public enum StockAdjustmentReason : short
{
    Correction = 1,
    Damage = 2,
    Expiry = 3,
    Loss = 4,
    Found = 5,
    Other = 99
}

public enum StockCountStatus : short
{
    Draft = 1,
    Counting = 2,
    Posted = 3,
    Cancelled = 4
}
