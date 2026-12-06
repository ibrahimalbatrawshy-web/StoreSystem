using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Domain.Customers;

public sealed class CustomerPayment
{
    private CustomerPayment() { }
    public CustomerPayment(string paymentNumber, long customerId, PaymentMethod paymentMethod, decimal amount, DateTime paymentDateUtc, long? cashSessionId = null, string? notes = null)
    {
        if (customerId <= 0) throw new ArgumentOutOfRangeException(nameof(customerId));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        PaymentNumber = Require(paymentNumber, nameof(paymentNumber), 50); PaymentMethod = paymentMethod ?? throw new ArgumentNullException(nameof(paymentMethod)); CustomerId = customerId; Amount = amount; PaymentDateUtc = paymentDateUtc; CashSessionId = cashSessionId; Notes = notes; Status = CustomerPaymentStatus.Completed;
    }
    public long Id { get; private set; }
    public string PaymentNumber { get; private set; } = null!;
    public long CustomerId { get; private set; }
    public long PaymentMethodId { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; } = null!;
    public DateTime PaymentDateUtc { get; private set; }
    public decimal Amount { get; private set; }
    public long? CashSessionId { get; private set; }
    public string? Notes { get; private set; }
    public CustomerPaymentStatus Status { get; private set; }
    public ICollection<PaymentAllocation> Allocations { get; } = new List<PaymentAllocation>();
    public decimal AllocatedAmount => Allocations.Sum(x => x.AllocatedAmount);
    public decimal UnallocatedAmount => Amount - AllocatedAmount;
    public PaymentAllocation Allocate(long salesInvoiceId, decimal amount)
    {
        if (Status != CustomerPaymentStatus.Completed) throw new InvalidOperationException("Only completed payments can be allocated.");
        if (salesInvoiceId <= 0 || amount <= 0 || amount > UnallocatedAmount) throw new ArgumentOutOfRangeException(nameof(amount));
        var allocation = new PaymentAllocation(this, salesInvoiceId, amount); Allocations.Add(allocation); return allocation;
    }
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}

public sealed class PaymentAllocation
{
    private PaymentAllocation() { }
    internal PaymentAllocation(CustomerPayment payment, long salesInvoiceId, decimal allocatedAmount) { CustomerPayment = payment; SalesInvoiceId = salesInvoiceId; AllocatedAmount = allocatedAmount; AllocationDateUtc = DateTime.UtcNow; }
    public long Id { get; private set; }
    public long CustomerPaymentId { get; private set; }
    public CustomerPayment CustomerPayment { get; private set; } = null!;
    public long SalesInvoiceId { get; private set; }
    public decimal AllocatedAmount { get; private set; }
    public DateTime AllocationDateUtc { get; private set; }
}
