namespace StoreManagement.Domain.Catalog;

public sealed class Brand : Entity
{
    private Brand() { }

    public Brand(string code, string name, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 120);
        NameAr = nameAr;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public ICollection<Product> Products { get; } = new List<Product>();

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
