using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Customers;

public sealed class CreditTerms : Entity
{
    private CreditTerms() { }
    public CreditTerms(string code, string name, int dueDays, BillingCycle billingCycle, decimal creditLimit, string? nameAr = null)
    {
        if (dueDays < 0) throw new ArgumentOutOfRangeException(nameof(dueDays));
        if (creditLimit < 0) throw new ArgumentOutOfRangeException(nameof(creditLimit));
        Code = Require(code, nameof(code), 30); Name = Require(name, nameof(name), 100); NameAr = nameAr; DueDays = dueDays; BillingCycle = billingCycle; CreditLimit = creditLimit;
    }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public int DueDays { get; private set; }
    public BillingCycle BillingCycle { get; private set; }
    public decimal CreditLimit { get; private set; }
    public DateTime CalculateDueDate(DateTime invoiceDateUtc) => invoiceDateUtc.Date.AddDays(DueDays);
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
