using Microsoft.Extensions.Logging.Abstractions;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Sales;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Services;
using Xunit;

namespace StoreManagement.Persistence.Tests;

public sealed class SalesServiceTests
{
    [Fact]
    public async Task PostCashSale_HoldAndResume_AndCreditLimitCheck_ShouldWork()
    {
        using var fixture = new StoreDbContextFixture();
        long productId, productUnitId, cashPmId, creditPmId, customerId;

        await using (var db = fixture.CreateContext())
        {
            var wh = new Warehouse("MAIN", "Main Warehouse");
            var cat = new Category("GEN", "General");
            var unit = new Unit("PCS", "Piece", UnitKind.Count);
            var pt = new PriceType("RETAIL", "Retail", PriceRole.Retail, true);
            var cashPm = new PaymentMethod("CASH", "Cash", PaymentMethodType.Cash);
            var creditPm = new PaymentMethod("CREDIT", "Credit", PaymentMethodType.CustomerCredit);
            var ct = new CustomerType("RET", "Retail");
            var cust = new Customer("CUS-001", "Al-Amal", ct);
            cust.SetCreditLimit(100m);

            var prod = new Product("EG-001", "Sugar 1kg", cat, unit);
            var pu = prod.ProductUnits.Single();
            pu.SetDefaultPrices(20m, 30m);

            db.Warehouses.Add(wh);
            db.Categories.Add(cat);
            db.Units.Add(unit);
            db.PriceTypes.Add(pt);
            db.PaymentMethods.AddRange(cashPm, creditPm);
            db.CustomerTypes.Add(ct);
            db.Customers.Add(cust);
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var sb = new StockBalance(wh.Id, prod.Id);
            sb.ApplyMovement(10m, 20m, false, DateTime.UtcNow);
            db.StockBalances.Add(sb);
            await db.SaveChangesAsync();

            productId = prod.Id;
            productUnitId = pu.Id;
            cashPmId = cashPm.Id;
            creditPmId = creditPm.Id;
            customerId = cust.Id;
        }

        var factory = new TestDbContextFactory(fixture);
        var sales = new SalesService(factory, NullLogger<SalesService>.Instance, TestManager.Instance);

        var items = new[] { new CartItemDto(productId, productUnitId, "EG-001", "Sugar 1kg", "Piece", 2m, 30m) };

        // 1. Hold & Resume
        var hold = await sales.HoldSaleAsync(items, customerId);
        Assert.True(hold.IsSuccess);

        var heldList = await sales.GetHeldSalesAsync();
        Assert.Single(heldList.Value);

        var resumed = await sales.ResumeHeldSaleAsync(heldList.Value[0].Id);
        Assert.True(resumed.IsSuccess);
        Assert.Single(resumed.Value.Items);
        Assert.Equal(customerId, resumed.Value.CustomerId);

        // 2. Post cash sale
        var withoutShift = await sales.PostSaleAsync(new PostSaleRequest(items, cashPmId, 100m));
        Assert.Equal("CASH_SESSION_REQUIRED", withoutShift.ErrorCode);
        await using (var db = fixture.CreateContext())
        {
            var register = new CashRegister("MAIN", "Main register", isDefault: true);
            db.CashRegisters.Add(register);
            await db.SaveChangesAsync();
        }
        var financialPosting = new FinancialPostingService(factory, TestManager.Instance);
        var sessionId = await financialPosting.OpenSessionAsync(10m);
        var cashSale = await sales.PostSaleAsync(new PostSaleRequest(items, cashPmId, 100m));
        Assert.True(cashSale.IsSuccess);
        Assert.Equal(60m, cashSale.Value.GrandTotal);
        Assert.Equal(40m, cashSale.Value.ChangeAmount);
        var reprint = await sales.GetSaleDetailsAsync(cashSale.Value.InvoiceId);
        Assert.True(reprint.IsSuccess, reprint.Error);
        Assert.Equal(40m, reprint.Value.ChangeAmount);
        Assert.Equal(60m, reprint.Value.PaidTotal);

        // 3. Exceed credit limit (limit = 100, requested = 150)
        var bigItems = new[] { new CartItemDto(productId, productUnitId, "EG-001", "Sugar 1kg", "Piece", 5m, 30m) };
        var creditFail = await sales.PostSaleAsync(new PostSaleRequest(bigItems, creditPmId, 0m, customerId));
        Assert.True(creditFail.IsFailure);
        Assert.Equal("CREDIT_LIMIT_EXCEEDED", creditFail.ErrorCode);

        // 4. Insufficient stock (available = 8, requested = 20)
        var tooMany = new[] { new CartItemDto(productId, productUnitId, "EG-001", "Sugar 1kg", "Piece", 20m, 30m) };
        var stockFail = await sales.PostSaleAsync(new PostSaleRequest(tooMany, cashPmId, 600m));
        Assert.True(stockFail.IsFailure);
        Assert.Equal("INSUFFICIENT_STOCK", stockFail.ErrorCode);
        Assert.Equal(0m, await financialPosting.CloseSessionAsync(sessionId, 70m));
    }
}
