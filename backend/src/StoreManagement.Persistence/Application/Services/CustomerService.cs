using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreManagement.Domain.Customers;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;
using StoreManagement.Persistence.Common.Exceptions;

namespace StoreManagement.Persistence.Application.Services;

public sealed class CustomerService : ICustomerService
{
    private readonly IAuthorizationService _auth;
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(IDbContextFactory<StoreDbContext> dbFactory, ILogger<CustomerService> logger, IAuthorizationService auth)
    {
        _auth = auth;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<CustomerSummaryDto>>> GetCustomersAsync(bool isArabic = true)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetCustomersAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var balances = await db.CustomerTransactions
                .AsNoTracking()
                .GroupBy(x => x.CustomerId)
                .Select(g => new { CustomerId = g.Key, Balance = g.Sum(x => x.Debit - x.Credit) })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Balance);

            var rows = await db.Customers
                .AsNoTracking()
                .Include(x => x.CustomerType)
                .Include(x => x.CreditTerms)
                .OrderByDescending(x => x.IsWalkIn)
                .ThenBy(x => x.Name)
                .ToListAsync();

            var list = rows.Select(c =>
            {
                balances.TryGetValue(c.Id, out var bal);
                return new CustomerSummaryDto(
                    c.Id,
                    c.CustomerCode,
                    isArabic ? (c.NameAr ?? c.Name) : c.Name,
                    c.Phone,
                    isArabic ? (c.CustomerType.NameAr ?? c.CustomerType.Name) : c.CustomerType.Name,
                    c.CreditTerms is null ? "-" : (isArabic ? (c.CreditTerms.NameAr ?? c.CreditTerms.Name) : c.CreditTerms.Name),
                    c.CreditLimit,
                    c.OpeningBalance + bal,
                    c.IsWalkIn,
                    c.IsActive);
            }).ToList();

            return Result.Success<IReadOnlyList<CustomerSummaryDto>>(list);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading customers");
            return Result.Failure<IReadOnlyList<CustomerSummaryDto>>(ex.Message);
        }
    }

    public async Task<Result<decimal>> GetCustomerBalanceAsync(long customerId)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetCustomerBalanceAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId);
            if (customer is null)
                return Result.Failure<decimal>(new EntityNotFoundException(nameof(Customer), customerId).Message, "NOT_FOUND");

            var ledgerBal = await db.CustomerTransactions
                .AsNoTracking()
                .Where(t => t.CustomerId == customerId)
                .SumAsync(t => (decimal?)(t.Debit - t.Credit)) ?? 0m;

            return Result.Success(customer.OpeningBalance + ledgerBal);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating balance for customer {CustomerId}", customerId);
            return Result.Failure<decimal>(ex.Message);
        }
    }

    public async Task<Result<long>> CreateCustomerAsync(CreateCustomerRequest request)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(CreateCustomerAsync));
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<long>("Customer code and name are required.", "VALIDATION_ERROR");

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var trimmedCode = request.Code.Trim();
            if (await db.Customers.AnyAsync(c => c.CustomerCode == trimmedCode))
                return Result.Failure<long>($"Code {trimmedCode} already exists.", "DUPLICATE_CODE");

            var type = await db.CustomerTypes.FirstOrDefaultAsync(x => x.Id == request.CustomerTypeId);
            if (type is null)
                return Result.Failure<long>(new EntityNotFoundException(nameof(CustomerType), request.CustomerTypeId).Message, "NOT_FOUND");

            CreditTerms? terms = request.CreditTermsId.HasValue
                ? await db.CreditTerms.FirstOrDefaultAsync(x => x.Id == request.CreditTermsId.Value)
                : null;

            var customer = new Customer(trimmedCode, request.Name.Trim(), type, terms, request.NameAr);
            if (request.CreditLimit > 0)
                customer.SetCreditLimit(request.CreditLimit);
            customer.UpdateContact(request.Phone, request.Email);

            db.Customers.Add(customer);
            db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "CreateCustomer", trimmedCode, _auth.CurrentUserId));
            await db.SaveChangesAsync();

            _logger.LogInformation("Created customer {CustomerId} Code={Code}", customer.Id, customer.CustomerCode);
            return Result.Success(customer.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating customer {Code}", request.Code);
            return Result.Failure<long>(ex.Message);
        }
    }
}
