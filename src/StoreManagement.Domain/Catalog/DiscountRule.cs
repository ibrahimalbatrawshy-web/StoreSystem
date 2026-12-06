namespace StoreManagement.Domain.Catalog;

public sealed class DiscountRule : Entity
{
    private DiscountRule() { }

    public DiscountRule(string code, string name, DiscountType discountType, decimal value, DateTime startsAtUtc, DateTime? endsAtUtc = null)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        if (discountType == DiscountType.Percentage && value > 100) throw new ArgumentOutOfRangeException(nameof(value));
        if (endsAtUtc.HasValue && endsAtUtc <= startsAtUtc) throw new ArgumentException("The end must be after the start.", nameof(endsAtUtc));
        Code = Require(code, nameof(code), 40);
        Name = Require(name, nameof(name), 150);
        DiscountType = discountType;
        Value = value;
        StartsAtUtc = startsAtUtc;
        EndsAtUtc = endsAtUtc;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public DiscountType DiscountType { get; private set; }
    public decimal Value { get; private set; }
    public decimal? MinimumQuantity { get; private set; }
    public decimal? MinimumAmount { get; private set; }
    public long? PriceTypeId { get; private set; }
    public DateTime StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public int Priority { get; private set; }
    public bool CanCombine { get; private set; }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
