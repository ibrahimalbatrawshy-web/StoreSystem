using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Sales;

public sealed class HeldSale : Entity
{
    private HeldSale() { }
    public HeldSale(string holdNumber, string payloadJson, long? customerId = null, long? cashSessionId = null, long? warehouseId = null)
    {
        HoldNumber = string.IsNullOrWhiteSpace(holdNumber) ? throw new ArgumentException("Value is required.", nameof(holdNumber)) : holdNumber.Trim(); PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? throw new ArgumentException("Value is required.", nameof(payloadJson)) : payloadJson; CustomerId = customerId; CashSessionId = cashSessionId; WarehouseId = warehouseId; HeldAtUtc = DateTime.UtcNow;
    }
    public string HoldNumber { get; private set; } = null!;
    public long? CustomerId { get; private set; }
    public long? CashSessionId { get; private set; }
    public long? WarehouseId { get; private set; }
    public string PayloadJson { get; private set; } = null!;
    public DateTime HeldAtUtc { get; private set; }
    public DateTime? ResumedAtUtc { get; private set; }
    public bool IsResumed { get; private set; }
    public void Resume() { if (IsResumed) throw new InvalidOperationException("The sale has already been resumed."); IsResumed = true; ResumedAtUtc = DateTime.UtcNow; }
}
