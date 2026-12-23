using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Cash;

public sealed class CashRegister : Entity
{
    private CashRegister() { }

    public CashRegister(string code, string name, bool isDefault = false, string? nameAr = null, string? location = null)
    {
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 100);
        NameAr = nameAr;
        Location = location;
        IsDefault = isDefault;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public string? Location { get; private set; }
    public bool IsDefault { get; private set; }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}
