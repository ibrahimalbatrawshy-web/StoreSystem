using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Sales;

public sealed class PaymentMethod : Entity
{
    private PaymentMethod() { }

    public PaymentMethod(string code, string name, PaymentMethodType methodType, bool requiresReference = false, bool affectsCashDrawer = true, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 30); Name = Require(name, nameof(name), 80); NameAr = nameAr; MethodType = methodType; RequiresReference = requiresReference; AffectsCashDrawer = affectsCashDrawer;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public PaymentMethodType MethodType { get; private set; }
    public bool RequiresReference { get; private set; }
    public bool AffectsCashDrawer { get; private set; }

    private static string Require(string value, string parameter, int maxLength) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) : value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
