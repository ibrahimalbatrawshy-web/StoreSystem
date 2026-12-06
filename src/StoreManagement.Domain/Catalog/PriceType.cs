namespace StoreManagement.Domain.Catalog;

public sealed class PriceType : Entity
{
    private PriceType() { }

    public PriceType(string code, string name, PriceRole role, bool isDefault = false, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 80);
        PriceRole = role;
        IsDefault = isDefault;
        NameAr = nameAr;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public PriceRole PriceRole { get; private set; }
    public bool IsDefault { get; private set; }
    public ICollection<ProductUnitPrice> ProductUnitPrices { get; } = new List<ProductUnitPrice>();

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
