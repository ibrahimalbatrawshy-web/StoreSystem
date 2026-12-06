namespace StoreManagement.Domain.Catalog;

public sealed class Unit : Entity
{
    private Unit() { }

    public Unit(string code, string name, UnitKind kind, string? symbol = null, int decimalPlaces = 0, bool isBaseUnitAllowed = true)
    {
        if (decimalPlaces is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(decimalPlaces));
        Code = Require(code, nameof(code), 20);
        Name = Require(name, nameof(name), 60);
        UnitKind = kind;
        Symbol = symbol;
        DecimalPlaces = decimalPlaces;
        IsBaseUnitAllowed = isBaseUnitAllowed;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public string? Symbol { get; private set; }
    public UnitKind UnitKind { get; private set; }
    public int DecimalPlaces { get; private set; }
    public bool IsBaseUnitAllowed { get; private set; }
    public ICollection<ProductUnit> ProductUnits { get; } = new List<ProductUnit>();

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
