namespace StoreManagement.Domain.Catalog;

public enum UnitKind : short
{
    Count = 1,
    Mass = 2,
    Volume = 3,
    Length = 4,
    Package = 5
}

public enum ProductType : short
{
    Stocked = 1,
    Service = 2
}

public enum BarcodeType : short
{
    Ean13 = 1,
    Ean8 = 2,
    Upc = 3,
    Internal = 4,
    Other = 99
}

public enum PriceRole : short
{
    Retail = 1,
    Wholesale = 2,
    Member = 3,
    Employee = 4,
    Promotional = 5,
    Purchase = 6
}

public enum DiscountType : short
{
    Percentage = 1,
    FixedAmount = 2,
    FixedUnitPrice = 3
}
