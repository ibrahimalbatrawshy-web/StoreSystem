using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Purchasing;

public sealed class Supplier : Entity
{
    private Supplier() { }
    public Supplier(string supplierCode, string name, string? nameAr = null, long? supplierTypeId = null, long? creditTermsId = null)
    {
        SupplierCode = Require(supplierCode, nameof(supplierCode), 40); Name = Require(name, nameof(name), 200); NameAr = nameAr; SupplierTypeId = supplierTypeId; CreditTermsId = creditTermsId;
    }
    public string SupplierCode { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public long? SupplierTypeId { get; private set; }
    public SupplierType? SupplierType { get; private set; }
    public long? CreditTermsId { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? TaxNumber { get; private set; }
    public string? Address { get; private set; }
    public decimal? CreditLimit { get; private set; }
    public int PaymentTermDays { get; private set; }

    public void UpdateContact(string? phone, string? email = null)
    {
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }

    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
