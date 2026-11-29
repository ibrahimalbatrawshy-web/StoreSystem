using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Domain.Security;

namespace StoreManagement.Infrastructure.Persistence;

internal static class CatalogSeedData
{
    private static readonly DateTime SeedDate = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerType>().HasData(
            new { Id = 1L, Code = "RETAIL", Name = "Retail Customer", NameAr = "عميل تجزئة", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "WHOLESALE", Name = "Wholesale Customer", NameAr = "عميل جملة", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<CreditTerms>().HasData(
            new { Id = 1L, Code = "CASH", Name = "Cash", NameAr = "نقدي", DueDays = 0, BillingCycle = BillingCycle.PerInvoice, CreditLimit = 0m, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "NET30", Name = "Net 30 Days", NameAr = "30 يوم", DueDays = 30, BillingCycle = BillingCycle.PerInvoice, CreditLimit = 10000m, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<Customer>().HasData(new
        {
            Id = 1L, CustomerCode = "WALK-IN", Name = "Walk-in Customer", NameAr = "عميل نقدي", CustomerTypeId = 1L,
            CreditTermsId = (long?)1, Phone = (string?)null, Email = (string?)null, Address = (string?)null,
            TaxNumber = (string?)null, CreditLimit = 0m, OpeningBalance = 0m, IsWalkIn = true, IsActive = true,
            CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<Warehouse>().HasData(new
        {
            Id = 1L, Code = "MAIN", Name = "Main Warehouse", NameAr = "المخزن الرئيسي", Address = (string?)null,
            IsDefault = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null,
            ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<Category>().HasData(new
        {
            Id = 1L, Code = "GROCERY", Name = "Grocery", NameAr = "بقالة", ParentCategoryId = (long?)null,
            SortOrder = 1, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null,
            ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<Brand>().HasData(new
        {
            Id = 1L, Code = "GENERIC", Name = "Generic", NameAr = "عام", IsActive = true,
            CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null,
            ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<Unit>().HasData(
            new { Id = 1L, Code = "PCS", Name = "Piece", NameAr = "قطعة", Symbol = "pcs", UnitKind = UnitKind.Count, DecimalPlaces = 0, IsBaseUnitAllowed = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "KG", Name = "Kilogram", NameAr = "كيلوغرام", Symbol = "kg", UnitKind = UnitKind.Mass, DecimalPlaces = 3, IsBaseUnitAllowed = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 3L, Code = "BOX", Name = "Box", NameAr = "علبة", Symbol = "box", UnitKind = UnitKind.Package, DecimalPlaces = 0, IsBaseUnitAllowed = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<PriceType>().HasData(
            new { Id = 1L, Code = "RETAIL", Name = "Retail", NameAr = "تجزئة", PriceRole = PriceRole.Retail, IsDefault = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "WHOLESALE", Name = "Wholesale", NameAr = "جملة", PriceRole = PriceRole.Wholesale, IsDefault = false, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 3L, Code = "PURCHASE", Name = "Purchase", NameAr = "شراء", PriceRole = PriceRole.Purchase, IsDefault = false, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<PaymentMethod>().HasData(
            new { Id = 1L, Code = "CASH", Name = "Cash", NameAr = "نقدي", MethodType = PaymentMethodType.Cash, RequiresReference = false, AffectsCashDrawer = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "CARD", Name = "Card", NameAr = "بطاقة", MethodType = PaymentMethodType.Card, RequiresReference = true, AffectsCashDrawer = false, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 3L, Code = "CREDIT", Name = "Customer Credit", NameAr = "آجل", MethodType = PaymentMethodType.CustomerCredit, RequiresReference = false, AffectsCashDrawer = false, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<SupplierType>().HasData(
            new { Id = 1L, Code = "WHOLESALER", Name = "Wholesaler", NameAr = "تاجر جملة", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "DISTRIBUTOR", Name = "Distributor", NameAr = "موزع", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 3L, Code = "MANUFACTURER", Name = "Manufacturer", NameAr = "مصنع", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<CashRegister>().HasData(new
        {
            Id = 1L, Code = "MAIN", Name = "Main Cash Register", NameAr = "الخزينة الرئيسية", Location = (string?)null,
            IsDefault = true, IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null,
            ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<ExpenseCategory>().HasData(
            new { Id = 1L, Code = "UTILITIES", Name = "Utilities", NameAr = "مرافق", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "TRANSPORT", Name = "Transport", NameAr = "نقل", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 3L, Code = "MAINTENANCE", Name = "Maintenance", NameAr = "صيانة", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<Permission>().HasData(
            new { Id = 1L, Code = "CATALOG.MANAGE", Name = "Manage catalog", NameAr = "إدارة الأصناف", Module = "Catalog", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 2L, Code = "SALES.POST", Name = "Post sales", NameAr = "ترحيل المبيعات", Module = "Sales", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 3L, Code = "PURCHASING.POST", Name = "Post purchasing", NameAr = "ترحيل المشتريات", Module = "Purchasing", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 4L, Code = "CASH.MANAGE", Name = "Manage cash", NameAr = "إدارة النقدية", Module = "Cash", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null },
            new { Id = 5L, Code = "SECURITY.MANAGE", Name = "Manage security", NameAr = "إدارة الصلاحيات", Module = "Security", IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null });

        modelBuilder.Entity<Role>().HasData(new
        {
            Id = 1L, Code = "ADMIN", Name = "Administrator", NameAr = "مدير النظام", IsSystemRole = true,
            IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<User>().HasData(new
        {
            Id = 1L, UserName = "admin", DisplayName = "Administrator", Email = (string?)null, PasswordHash = "NOT_CONFIGURED",
            Status = UserStatus.Active, FailedLoginAttempts = 0, LastLoginAtUtc = (DateTime?)null,
            IsActive = true, CreatedAtUtc = SeedDate, CreatedByUserId = (long?)null, ModifiedAtUtc = (DateTime?)null, ModifiedByUserId = (long?)null
        });

        modelBuilder.Entity<RolePermission>().HasData(
            new { RoleId = 1L, PermissionId = 1L, Effect = PermissionEffect.Allow },
            new { RoleId = 1L, PermissionId = 2L, Effect = PermissionEffect.Allow },
            new { RoleId = 1L, PermissionId = 3L, Effect = PermissionEffect.Allow },
            new { RoleId = 1L, PermissionId = 4L, Effect = PermissionEffect.Allow },
            new { RoleId = 1L, PermissionId = 5L, Effect = PermissionEffect.Allow });

        modelBuilder.Entity<UserRole>().HasData(new
        {
            UserId = 1L, RoleId = 1L, AssignedAtUtc = SeedDate, AssignedByUserId = (long?)null
        });
    }
}
