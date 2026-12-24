using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;
using StoreManagement.Persistence.Common.Exceptions;

namespace StoreManagement.Persistence.Application.Services;

public sealed class SalesService : ISalesService
{
    private readonly IAuthorizationService _auth;
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ILogger<SalesService> _logger;

    public SalesService(IDbContextFactory<StoreDbContext> dbFactory, ILogger<SalesService> logger, IAuthorizationService auth)
    {
        _auth = auth;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<Result<PostedSaleDto>> PostSaleAsync(PostSaleRequest request, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Cashier, nameof(PostSaleAsync));
        if (request.Items.Count == 0)
            return Result.Failure<PostedSaleDto>("Cart is empty.", "EMPTY_CART");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);

            var warehouse = await db.Warehouses.FirstOrDefaultAsync(x => x.IsDefault && x.IsActive, ct)
                            ?? await db.Warehouses.FirstOrDefaultAsync(x => x.IsActive, ct);
            if (warehouse is null)
                return Result.Failure<PostedSaleDto>("No active default warehouse configured.", "NOT_FOUND");

            var priceType = await db.PriceTypes.FirstOrDefaultAsync(x => x.IsDefault && x.IsActive, ct)
                            ?? await db.PriceTypes.FirstOrDefaultAsync(x => x.IsActive, ct);
            if (priceType is null)
                return Result.Failure<PostedSaleDto>("No active price type configured.", "NOT_FOUND");

            var paymentMethod = await db.PaymentMethods.FirstOrDefaultAsync(x => x.Id == request.PaymentMethodId && x.IsActive, ct);
            if (paymentMethod is null)
                return Result.Failure<PostedSaleDto>(new EntityNotFoundException(nameof(PaymentMethod), request.PaymentMethodId).Message, "NOT_FOUND");

            if (!_auth.IsInRole(AppRole.Manager) &&
                (paymentMethod.MethodType != PaymentMethodType.Cash || request.CardPart != 0 || request.CustomerId.HasValue))
                return Result.Failure<PostedSaleDto>("Cash sales only.", "NOT_AUTHORIZED");

            var isCredit = paymentMethod.MethodType == PaymentMethodType.CustomerCredit;
            Customer? customer = null;
            if (request.CustomerId.HasValue)
                customer = await db.Customers.Include(c => c.CreditTerms).FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value, ct);

            if (isCredit && (customer is null || customer.IsWalkIn))
                return Result.Failure<PostedSaleDto>("Please select a registered customer (not Walk-in) for a credit sale.", "CREDIT_CUSTOMER_REQUIRED");

            await using var tx = await CashDrawer.BeginPostingAsync(db, ct);
            var openSession = await CashDrawer.OpenSessions(db).SingleOrDefaultAsync(ct);
            if ((isCredit ? request.TenderAmount > 0m : paymentMethod.AffectsCashDrawer) && openSession is null)
                return Result.Failure<PostedSaleDto>("Open a shift on the default cash register before posting a cash sale.", "CASH_SESSION_REQUIRED");

            try
            {
                var invoiceNumber = string.IsNullOrWhiteSpace(request.InvoiceNumber)
                    ? await NextSalesInvoiceNumberAsync(db, ct)
                    : request.InvoiceNumber.Trim();

                var invoice = new SalesInvoice(
                    invoiceNumber,
                    warehouse.Id,
                    priceType,
                    DateTime.UtcNow,
                    customer?.Id,
                    openSession?.Id);

                var lineBalances = new List<(SalesInvoiceLine Line, StockBalance Balance, Domain.Catalog.Product Product)>();
                var plans = await ProductService.PlansAsync(db,request.Items.Select(i => i.ProductUnitId).ToArray());
                var checkedUnits = new Dictionary<long,decimal>();

                foreach (var item in request.Items)
                {
                    var product = await db.Products.SingleAsync(x => x.Id == item.ProductId, ct);
                    var productUnit = await db.ProductUnits
                        .Include(x => x.Product)
                        .Include(x => x.Unit)
                        .SingleAsync(x => x.Id == item.ProductUnitId, ct);

                    var balance = await db.StockBalances.SingleOrDefaultAsync(
                        x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id, ct);

                    if (balance is null)
                    {
                        if (!product.AllowNegativeStock)
                            return Result.Failure<PostedSaleDto>(new InsufficientStockException(product.Name, 0m, item.Quantity).Message, "INSUFFICIENT_STOCK");

                        balance = new StockBalance(warehouse.Id, product.Id);
                        db.StockBalances.Add(balance);
                    }

                    if (!Domain.Trading.Valid(item.Quantity,productUnit.Unit.DecimalPlaces) || Domain.Trading.Money(item.UnitPrice*item.Quantity)<=0)
                        return Result.Failure<PostedSaleDto>("Invalid unit quantity or line total.", "INVALID_QUANTITY");
                    var neededBase = productUnit.ToBaseQuantity(item.Quantity);
                    checkedUnits[product.Id] = checkedUnits.GetValueOrDefault(product.Id) + neededBase;
                    var expired = await LotService.ExpiredAsync(db,warehouse.Id,product.Id);
                    if ((!product.AllowNegativeStock || expired > 0) && balance.AvailableBase - expired < checkedUnits[product.Id])
                        return Result.Failure<PostedSaleDto>(new InsufficientStockException(product.Name, balance.AvailableBase - expired, checkedUnits[product.Id]).Message, "INSUFFICIENT_STOCK");

                    var retail = productUnit.DefaultRetailPrice ?? 0;
                    var plan = plans.GetValueOrDefault(productUnit.Id);
                    var expected = plan?.Price(retail,item.Quantity,Domain.Catalog.SellingPlan.Today) ?? retail;
                    if (!product.IsActive || !productUnit.IsActive || productUnit.ProductId != product.Id ||
                        ((!_auth.IsInRole(AppRole.Manager) || plan != null || item.Retail != null) && expected != item.UnitPrice))
                        return Result.Failure<PostedSaleDto>("Check the product and current retail price.", "INVALID_PRICE");

                    var invLine = invoice.AddLine(product, productUnit, item.Quantity, item.UnitPrice, costAtSale: balance.AverageCostBase);
                    lineBalances.Add((invLine, balance, product));
                }

                invoice.Post();

                if (!isCredit && request.TenderAmount < invoice.GrandTotal)
                    return Result.Failure<PostedSaleDto>($"Tender amount ({request.TenderAmount:N2}) is less than total ({invoice.GrandTotal:N2}).", "INSUFFICIENT_TENDER");

                if (isCredit && (request.TenderAmount < 0m || request.TenderAmount >= invoice.GrandTotal ||
                    decimal.Round(request.TenderAmount, 2) != request.TenderAmount))
                    return Result.Failure<PostedSaleDto>("Invalid credit deposit.", "INVALID_DEPOSIT");

                var payAmount = Math.Min(request.TenderAmount, invoice.GrandTotal);
                var card = request.CardPart == 0 ? null : await db.PaymentMethods.SingleOrDefaultAsync(m =>
                    m.IsActive && m.Code == "CARD" && m.MethodType == PaymentMethodType.Card && !m.AffectsCashDrawer,ct);
                if (request.CardPart != 0 && (card == null || paymentMethod.MethodType != PaymentMethodType.Cash ||
                    !paymentMethod.AffectsCashDrawer || request.CardPart <= 0 || request.CardPart >= payAmount ||
                    decimal.Round(request.CardPart,2) != request.CardPart || request.TenderAmount != payAmount))
                    return Result.Failure<PostedSaleDto>("Invalid card amount.", "INVALID_SPLIT");
                var settlement = paymentMethod;
                if (isCredit && payAmount > 0m)
                {
                    settlement = await db.PaymentMethods.FirstOrDefaultAsync(m => m.Code == "CASH" &&
                        m.IsActive && m.MethodType == PaymentMethodType.Cash && m.AffectsCashDrawer, ct);
                    if (settlement is null)
                        return Result.Failure<PostedSaleDto>("Cash payment method unavailable.", "NOT_FOUND");
                }

                if (isCredit && customer is not null && customer.CreditLimit > 0m)
                {
                    var existingBalance = await db.CustomerTransactions
                        .AsNoTracking()
                        .Where(t => t.CustomerId == customer.Id)
                        .SumAsync(t => (decimal?)(t.Debit - t.Credit), ct) ?? 0m;
                    var projected = customer.OpeningBalance + existingBalance + invoice.GrandTotal - payAmount;
                    if (projected > customer.CreditLimit)
                        return Result.Failure<PostedSaleDto>(
                            new CreditLimitExceededException(customer.Name, customer.CreditLimit, projected).Message,
                            "CREDIT_LIMIT_EXCEEDED");
                }

                db.SalesInvoices.Add(invoice);
                var profile=await ControlService.LatestAsync<Domain.StoreProfile>(db,"Profile");
                db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "Sale", invoice.InvoiceNumber, _auth.CurrentUserId,
                    newValuesJson:profile==null?null:JsonSerializer.Serialize(profile)));
                db.Entry(invoice).Property(x => x.CreatedByUserId).CurrentValue = _auth.CurrentUserId;
                await db.SaveChangesAsync(ct);

                foreach (var (invLine, balance, product) in lineBalances)
                {
                    var before = balance.QuantityBase;
                    balance.ApplyMovement(-invLine.QuantityBase, balance.AverageCostBase, product.AllowNegativeStock, invoice.InvoiceDateUtc);
                    db.StockMovements.Add(new StockMovement(
                        warehouse.Id,
                        product.Id,
                        StockMovementType.Sale,
                        -invLine.QuantityBase,
                        before,
                        balance.QuantityBase,
                        invLine.CostAtSale,
                        invoice.Id,
                        invLine.Id));
                }

                if (payAmount > 0m)
                {
                    db.SalesPayments.Add(new SalesPayment(
                        invoice,
                        settlement,
                        payAmount - request.CardPart,
                        invoice.InvoiceDateUtc,
                        openSession?.Id,
                        settlement.RequiresReference ? $"REF-{invoice.InvoiceNumber}" : null));
                    if (card != null)
                        db.SalesPayments.Add(new SalesPayment(invoice,card,request.CardPart,invoice.InvoiceDateUtc,
                            openSession?.Id,card.RequiresReference ? $"REF-{invoice.InvoiceNumber}" : null));
                    if (paymentMethod.MethodType == PaymentMethodType.Cash && card == null)
                        invoice.RecordCashTender(request.TenderAmount);
                    else
                        invoice.AddPayment(payAmount);

                    if (openSession is not null && settlement.AffectsCashDrawer)
                    {
                        db.CashTransactions.Add(new CashTransaction(
                            openSession.Id,
                            CashTransactionType.Sale,
                            CashDirection.In,
                            payAmount - request.CardPart,
                            invoice.InvoiceDateUtc,
                            2,
                            invoice.Id,
                            $"POS Sale {invoice.InvoiceNumber}"));
                    }
                }

                if (customer is not null && !customer.IsWalkIn)
                {
                    var currentBal = await db.CustomerTransactions
                        .AsNoTracking()
                        .Where(t => t.CustomerId == customer.Id)
                        .SumAsync(t => (decimal?)(t.Debit - t.Credit), ct) ?? 0m;

                    var afterSaleBal = customer.OpeningBalance + currentBal + invoice.GrandTotal;
                    db.CustomerTransactions.Add(new CustomerTransaction(
                        customer.Id,
                        CustomerTransactionType.Sale,
                        2,
                        invoice.Id,
                        invoice.GrandTotal,
                        0m,
                        afterSaleBal,
                        invoice.InvoiceDateUtc,
                        isCredit ? customer.CreditTerms?.CalculateDueDate(invoice.InvoiceDateUtc) : null));

                    if (payAmount > 0m)
                    {
                        db.CustomerTransactions.Add(new CustomerTransaction(
                            customer.Id,
                            CustomerTransactionType.Payment,
                            2,
                            invoice.Id,
                            0m,
                            payAmount,
                            afterSaleBal - payAmount,
                            invoice.InvoiceDateUtc));
                    }
                }

                await db.SaveChangesAsync(ct);
                if (tx is not null)
                    await tx.CommitAsync(ct);

                _logger.LogInformation("Posted sale {InvoiceNumber} Total={GrandTotal} Paid={PaidTotal}", invoice.InvoiceNumber, invoice.GrandTotal, invoice.PaidTotal);

                return Result.Success(new PostedSaleDto(
                    invoice.Id,
                    invoice.InvoiceNumber,
                    invoice.InvoiceDateUtc,
                    invoice.GrandTotal,
                    invoice.PaidTotal,
                    invoice.ChangeAmount,
                    customer?.NameAr ?? customer?.Name,
                    card == null ? paymentMethod.NameAr ?? paymentMethod.Name : $"Cash {payAmount-request.CardPart:N2} / Card {request.CardPart:N2}",
                    request.Items, _auth.CurrentUserName,profile));
            }
            catch
            {
                if (tx is not null)
                    await tx.RollbackAsync(ct);
                throw;
            }
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict posting sale");
            return Result.Failure<PostedSaleDto>(new ConcurrencyConflictException(nameof(StockBalance), ex).Message, "CONCURRENCY_CONFLICT");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error posting sale");
            return Result.Failure<PostedSaleDto>(ex.Message);
        }
    }

    public async Task<Result<string>> HoldSaleAsync(IReadOnlyList<CartItemDto> items, long? customerId, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(HoldSaleAsync));
        if (items.Count == 0)
            return Result.Failure<string>("Cart is empty.", "EMPTY_CART");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var warehouse = await db.Warehouses.FirstOrDefaultAsync(x => x.IsDefault && x.IsActive, ct)
                            ?? await db.Warehouses.FirstOrDefaultAsync(x => x.IsActive, ct);
            var openSession = await CashDrawer.OpenSessions(db).SingleOrDefaultAsync(ct);

            var payload = JsonSerializer.Serialize(items);
            var holdNumber = $"HOLD-{DateTime.UtcNow:yyyyMMddHHmmss}";
            var held = new HeldSale(holdNumber, payload, customerId, openSession?.Id, warehouse?.Id);
            db.HeldSales.Add(held);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation("Held sale {HoldNumber} with {Count} items", holdNumber, items.Count);
            return Result.Success(holdNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error holding sale");
            return Result.Failure<string>(ex.Message);
        }
    }

    public async Task<Result<IReadOnlyList<HeldSaleSummaryDto>>> GetHeldSalesAsync(CancellationToken ct = default)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetHeldSalesAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var held = await db.HeldSales
                .AsNoTracking()
                .Where(h => !h.IsResumed)
                .OrderByDescending(h => h.HeldAtUtc)
                .Take(20)
                .ToListAsync(ct);

            var result = held.Select(h =>
            {
                var items = JsonSerializer.Deserialize<List<CartItemDto>>(h.PayloadJson) ?? [];
                return new HeldSaleSummaryDto(
                    h.Id,
                    h.HoldNumber,
                    h.HeldAtUtc,
                    h.CustomerId,
                    items.Count,
                    items.Sum(i => decimal.Round(i.Quantity * i.UnitPrice, 2)));
            }).ToList();

            return Result.Success<IReadOnlyList<HeldSaleSummaryDto>>(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading held sales");
            return Result.Failure<IReadOnlyList<HeldSaleSummaryDto>>(ex.Message);
        }
    }

    public async Task<Result<ResumedSaleDto>> ResumeHeldSaleAsync(long heldSaleId, CancellationToken ct = default)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(ResumeHeldSaleAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var held = await db.HeldSales.FirstOrDefaultAsync(h => h.Id == heldSaleId && !h.IsResumed, ct);
            if (held is null)
                return Result.Failure<ResumedSaleDto>(new EntityNotFoundException(nameof(HeldSale), heldSaleId).Message, "NOT_FOUND");

            var rawItems = JsonSerializer.Deserialize<List<CartItemDto>>(held.PayloadJson) ?? [];
            var resolved = new List<CartItemDto>();

            foreach (var item in rawItems)
            {
                if (item.ProductUnitId > 0 && item.ProductId > 0)
                {
                    resolved.Add(item);
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(item.SKU))
                {
                    var pu = await db.ProductUnits.AsNoTracking()
                        .Include(x => x.Product)
                        .Include(x => x.Unit)
                        .FirstOrDefaultAsync(x => x.Product.SKU == item.SKU && x.IsBaseUnit, ct);
                    if (pu is not null)
                    {
                        resolved.Add(item with
                        {
                            ProductId = pu.ProductId,
                            ProductUnitId = pu.Id,
                            UnitName = pu.Unit.Name
                        });
                    }
                }
            }

            var ids = resolved.Select(i => i.ProductUnitId).ToArray();
            var plans = await ProductService.PlansAsync(db,ids);
            var prices = await db.ProductUnits.Include(u=>u.Unit).Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id,u => new {u.DefaultRetailPrice,u.Unit.DecimalPlaces},ct);
            resolved = resolved.Select(i => (i with { Retail = prices.GetValueOrDefault(i.ProductUnitId)?.DefaultRetailPrice, Scale=prices.GetValueOrDefault(i.ProductUnitId)?.DecimalPlaces??0,
                Plan = plans.GetValueOrDefault(i.ProductUnitId) }).Reprice(i.Quantity)).ToList();
            held.Resume();
            await db.SaveChangesAsync(ct);

            _logger.LogInformation("Resumed held sale {HoldNumber}", held.HoldNumber);
            return Result.Success(new ResumedSaleDto(held.HoldNumber, held.CustomerId, resolved));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resuming held sale {HeldSaleId}", heldSaleId);
            return Result.Failure<ResumedSaleDto>(ex.Message);
        }
    }

    public async Task<Result<PostedSaleDto>> GetSaleDetailsAsync(long invoiceId, CancellationToken ct = default, bool isArabic = false)
    {
        await _auth.EnsureCurrentAsync(AppRole.Cashier, nameof(GetSaleDetailsAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var inv = await SalesHistoryService.AccessibleInvoices(db, _auth)
                .Include(x => x.Lines).ThenInclude(l => l.Product)
                .FirstOrDefaultAsync(x => x.Id == invoiceId, ct);

            if (inv is null)
                return Result.Failure<PostedSaleDto>(new EntityNotFoundException(nameof(SalesInvoice), invoiceId).Message, "NOT_FOUND");

            string? customerName = null;
            if (inv.CustomerId.HasValue)
            {
                var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == inv.CustomerId.Value, ct);
                customerName = isArabic ? c?.NameAr ?? c?.Name : c?.Name;
            }

            var items = inv.Lines.OrderBy(l => l.Id).Select(l => new CartItemDto(
                l.ProductId,
                l.ProductUnitId,
                l.Product.SKU,
                l.ProductNameSnapshot,
                l.UnitNameSnapshot,
                l.Quantity,
                l.UnitPrice) { RecordedLineTotal = l.LineTotal }).ToList();

            var payments = await db.SalesPayments
                .AsNoTracking()
                .Where(p => p.SalesInvoiceId == inv.Id && p.Status == PaymentStatus.Completed)
                .OrderBy(p => p.Id)
                .Select(p => new { p.Amount, Name = isArabic ? p.PaymentMethod.NameAr ?? p.PaymentMethod.Name : p.PaymentMethod.Name })
                .ToListAsync(ct);
            var paymentName = payments.Count > 0 && payments.Sum(p => p.Amount) >= inv.GrandTotal ? string.Join(" / ", payments.Select(p => payments.Count > 1 ? $"{p.Name} {p.Amount:N2}" : p.Name))
                : inv.CustomerId.HasValue && inv.GrandTotal > 0m && inv.Status == SalesDocumentStatus.Posted
                    ? (isArabic ? "آجل" : "Credit") : "—";

            var profileJson=await db.AuditEntries.Where(a=>a.EntityName=="Desktop" && a.Action=="Sale" && a.EntityId==inv.InvoiceNumber)
                .Select(a=>a.NewValuesJson).FirstOrDefaultAsync(ct);
            return Result.Success(new PostedSaleDto(
                inv.Id,
                inv.InvoiceNumber,
                inv.InvoiceDateUtc,
                inv.GrandTotal,
                payments.Sum(p => p.Amount),
                inv.ChangeAmount,
                customerName,
                paymentName,
                items, await db.Users.Where(u => u.Id == inv.CreatedByUserId).Select(u => u.UserName).SingleOrDefaultAsync(ct),
                profileJson==null?null:JsonSerializer.Deserialize<Domain.StoreProfile>(profileJson)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading sale details {InvoiceId}", invoiceId);
            return Result.Failure<PostedSaleDto>(ex.Message);
        }
    }

    private static async Task<string> NextSalesInvoiceNumberAsync(StoreDbContext db, CancellationToken ct)
    {
        var prefix = $"SINV-{DateTime.Now.Year}";
        var codes = await db.SalesInvoices
            .AsNoTracking()
            .Where(s => s.InvoiceNumber.StartsWith(prefix))
            .Select(s => s.InvoiceNumber)
            .ToListAsync(ct);

        var max = 0;
        foreach (var code in codes)
        {
            var tail = code.AsSpan(prefix.Length).TrimStart('-');
            if (int.TryParse(tail, out var num) && num > max)
                max = num;
        }
        return $"{prefix}-{(max + 1):D4}";
    }
}
