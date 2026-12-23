using StoreManagement.Domain.Sales;

namespace StoreManagement.Domain.Purchasing;

public enum SupplierPaymentStatus : short
{
    Completed = 1,
    Voided = 2,
    Reversed = 3
}

public sealed class SupplierPayment
{
    private SupplierPayment() { }

    public SupplierPayment(
        string paymentNumber,
        long supplierId,
        PaymentMethod paymentMethod,
        decimal amount,
        DateTime paymentDateUtc,
        long? cashSessionId = null,
        string? notes = null)
    {
        if (supplierId <= 0) throw new ArgumentOutOfRangeException(nameof(supplierId));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));

        PaymentNumber = Require(paymentNumber, nameof(paymentNumber), 50);
        PaymentMethod = paymentMethod ?? throw new ArgumentNullException(nameof(paymentMethod));
        SupplierId = supplierId;
        Amount = amount;
        PaymentDateUtc = paymentDateUtc;
        CashSessionId = cashSessionId;
        Notes = notes;
        Status = SupplierPaymentStatus.Completed;
    }

    public long Id { get; private set; }
    public string PaymentNumber { get; private set; } = null!;
    public long SupplierId { get; private set; }
    public Supplier Supplier { get; private set; } = null!;
    public long PaymentMethodId { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; } = null!;
    public DateTime PaymentDateUtc { get; private set; }
    public decimal Amount { get; private set; }
    public long? CashSessionId { get; private set; }
    public string? Notes { get; private set; }
    public SupplierPaymentStatus Status { get; private set; }
    public ICollection<SupplierPaymentAllocation> Allocations { get; } = new List<SupplierPaymentAllocation>();

    public decimal AllocatedAmount => Allocations.Sum(x => x.AllocatedAmount);
    public decimal UnallocatedAmount => Amount - AllocatedAmount;

    public SupplierPaymentAllocation Allocate(long purchaseInvoiceId, decimal amount)
    {
        if (Status != SupplierPaymentStatus.Completed) throw new InvalidOperationException("Only completed payments can be allocated.");
        if (purchaseInvoiceId <= 0 || amount <= 0 || amount > UnallocatedAmount) throw new ArgumentOutOfRangeException(nameof(amount));

        var allocation = new SupplierPaymentAllocation(this, purchaseInvoiceId, amount);
        Allocations.Add(allocation);
        return allocation;
    }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}

public sealed class SupplierPaymentAllocation
{
    private SupplierPaymentAllocation() { }

    internal SupplierPaymentAllocation(SupplierPayment payment, long purchaseInvoiceId, decimal allocatedAmount)
    {
        SupplierPayment = payment;
        PurchaseInvoiceId = purchaseInvoiceId;
        AllocatedAmount = allocatedAmount;
        AllocationDateUtc = DateTime.UtcNow;
    }

    public long Id { get; private set; }
    public long SupplierPaymentId { get; private set; }
    public SupplierPayment SupplierPayment { get; private set; } = null!;
    public long PurchaseInvoiceId { get; private set; }
    public decimal AllocatedAmount { get; private set; }
    public DateTime AllocationDateUtc { get; private set; }
}
