namespace StoreManagement.Domain.Catalog;

public sealed class Category : Entity
{
    private Category() { }

    public Category(string code, string name, string? nameAr = null, long? parentCategoryId = null)
    {
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 120);
        NameAr = nameAr;
        ParentCategoryId = parentCategoryId;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public long? ParentCategoryId { get; private set; }
    public int SortOrder { get; private set; }
    public ICollection<Product> Products { get; } = new List<Product>();

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
