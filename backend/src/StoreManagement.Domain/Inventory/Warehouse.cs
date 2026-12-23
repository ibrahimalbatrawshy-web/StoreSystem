using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Inventory;

public sealed class Warehouse : Entity
{
    private Warehouse() { }

    public Warehouse(string code, string name, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 120);
        NameAr = nameAr;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public string? Address { get; private set; }
    public bool IsDefault { get; private set; }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
