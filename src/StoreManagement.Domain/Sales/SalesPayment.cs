using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Sales;

public sealed class SalesPayment
{
    private SalesPayment() { }

    public SalesPayment(SalesInvoice salesInvoice, PaymentMethod paymentMethod, decimal amount, DateTime paymentDateUtc, long? cashSessionId = null, string? referenceNumber = null)
    {
        SalesInvoice = salesInvoice ?? throw new ArgumentNullException(nameof(salesInvoice));
        PaymentMethod = paymentMethod ?? throw new ArgumentNullException(nameof(paymentMethod));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        if (paymentMethod.RequiresReference && string.IsNullOrWhiteSpace(referenceNumber)) throw new ArgumentException("A reference is required for this payment method.", nameof(referenceNumber));
        if (amount > salesInvoice.BalanceDue && paymentMethod.MethodType != PaymentMethodType.Cash) throw new ArgumentOutOfRangeException(nameof(amount), "Only cash payments can exceed the invoice balance and produce change.");
        Amount = amount; PaymentDateUtc = paymentDateUtc; CashSessionId = cashSessionId; ReferenceNumber = referenceNumber; Status = PaymentStatus.Completed;
    }

    public long Id { get; private set; }
    public long SalesInvoiceId { get; private set; }
    public SalesInvoice SalesInvoice { get; private set; } = null!;
    public long PaymentMethodId { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public DateTime PaymentDateUtc { get; private set; }
    public long? CashSessionId { get; private set; }
    public string? ReferenceNumber { get; private set; }
    public PaymentStatus Status { get; private set; }
}
