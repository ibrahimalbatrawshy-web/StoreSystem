using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Customers;

public sealed class Customer : Entity
{
    private Customer() { }
    public Customer(string customerCode, string name, CustomerType customerType, CreditTerms? creditTerms = null, string? nameAr = null)
    {
        CustomerCode = Require(customerCode, nameof(customerCode), 40); Name = Require(name, nameof(name), 200); CustomerType = customerType ?? throw new ArgumentNullException(nameof(customerType)); CreditTerms = creditTerms; NameAr = nameAr; CreditLimit = creditTerms?.CreditLimit ?? 0m; IsWalkIn = false;
    }
    public string CustomerCode { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public long CustomerTypeId { get; private set; }
    public CustomerType CustomerType { get; private set; } = null!;
    public long? CreditTermsId { get; private set; }
    public CreditTerms? CreditTerms { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? TaxNumber { get; private set; }
    public decimal CreditLimit { get; private set; }
    public decimal OpeningBalance { get; private set; }
    public bool IsWalkIn { get; private set; }
    public void SetOpeningBalance(decimal balance) { OpeningBalance = balance; }
    public void SetCreditLimit(decimal creditLimit) { CreditLimit = creditLimit < 0m ? 0m : creditLimit; }
    public void UpdateContact(string? phone, string? email = null)
    {
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }
    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
