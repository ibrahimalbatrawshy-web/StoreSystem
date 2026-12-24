using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Security;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common.Exceptions;

namespace StoreManagement.Persistence.Application.Services;

public enum LoginResult { Success, Invalid, Wait, AlreadyConfigured }

public sealed class AuthorizationService(IDbContextFactory<StoreDbContext> factory) : IAuthorizationService
{
    private readonly PasswordHasher<User> hasher = new();
    public string CurrentUserName { get; private set; } = "";
    public long CurrentUserId { get; private set; }
    public AppRole CurrentRole { get; private set; }
    public bool IsInRole(AppRole role) => CurrentUserId > 0 && CurrentRole >= role;

    public void EnsureRole(AppRole role, string actionName)
    {
        if (!IsInRole(role)) throw new UnauthorizedActionException(actionName);
    }

    public void SignOut()
    {
        CurrentRole = AppRole.SignedOut;
        CurrentUserName = "";
        CurrentUserId = 0;
        credential = null;
    }

    private string? credential;

    public async Task EnsureCurrentAsync(AppRole minimumRole, string actionName)
    {
        EnsureRole(minimumRole, actionName);
        await using var db = await factory.CreateDbContextAsync();
        var user = await db.Users.AsNoTracking().Include(u => u.UserRoles).ThenInclude(r => r.Role)
            .SingleOrDefaultAsync(u => u.Id == CurrentUserId);
        if (user == null || user.PasswordHash != credential || RoleOf(user) != CurrentRole)
            throw new UnauthorizedActionException(actionName);
        var permission = actionName switch
        {
            "PostSaleAsync" => "sale", "PostReturnAsync" => "return",
            "CreateProductAsync" or "UpdateProductAsync" or "DeleteProductAsync" or "SaveOfferAsync" => "catalog",
            "Purchase" or "CreateSupplier" => "purchase", "PostAsync" => "stock",
            "CollectCustomerPaymentAsync" or "PaySupplierAsync" or "CreateCustomerAsync" => "accounts",
            "PostExpenseAsync" or "OpenSessionAsync" or "CloseSessionAsync" => "cash",
            "Transfer" => "transfer", _ => null
        };
        if (CurrentRole!=AppRole.Admin && permission!=null &&
            (await ControlService.LatestAsync<Domain.Restrictions>(db,"Rules",CurrentUserId.ToString()))?.Blocked.Contains(permission)==true)
            throw new UnauthorizedActionException(actionName);
    }

    internal static AppRole RoleOf(User user)
    {
        if (!user.IsActive || user.Status != UserStatus.Active) return AppRole.SignedOut;
        var roles = user.UserRoles.Where(r => r.Role.IsActive).Select(r => r.Role.Code).ToArray();
        if (roles.Contains("ADMIN")) return AppRole.Admin;
        if (roles.Contains("MANAGER")) return AppRole.Manager;
        return roles.Contains("CASHIER") ? AppRole.Cashier : AppRole.SignedOut;
    }

    private static async Task<User?> PendingAdmin(StoreDbContext db)
    {
        var admin = await db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role)
            .SingleOrDefaultAsync(u => u.Id == 1 && u.UserName == "admin" && u.PasswordHash == "NOT_CONFIGURED");
        return admin != null && RoleOf(admin) == AppRole.Admin && !await db.Users.AnyAsync(u => u.Id != 1)
            ? admin : null;
    }

    public async Task<bool> NeedsSetupAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await PendingAdmin(db) != null;
    }

    public static bool ValidPassword(string value) =>
        value is { Length: >= 8 and <= 128 } && !string.IsNullOrWhiteSpace(value);

    public async Task<LoginResult> SetupAsync(string managerPassword, string cashierPassword)
    {
        if (!ValidPassword(managerPassword) || !ValidPassword(cashierPassword) || managerPassword == cashierPassword)
            return LoginResult.Invalid;
        await using var db = await factory.CreateDbContextAsync();
        var admin = await PendingAdmin(db);
        if (admin == null) return LoginResult.AlreadyConfigured;
        var role = await db.Roles.SingleOrDefaultAsync(r => r.Code == "CASHIER")
            ?? new Role("CASHIER", "Cashier", true, "كاشير");
        if (!role.IsActive) return LoginResult.Invalid;
        admin.SetPasswordHash(hasher.HashPassword(admin, managerPassword));
        var cashier = new User("cashier", "Cashier", "NOT_CONFIGURED");
        cashier.SetPasswordHash(hasher.HashPassword(cashier, cashierPassword));
        db.UserRoles.Add(new UserRole(cashier, role, admin.Id));
        // SQL Server commits both credentials and the role assignment together.
        await db.SaveChangesAsync();
        return LoginResult.Success;
    }

    public async Task<LoginResult> LoginAsync(string name, string password)
    {
        SignOut();
        if (!ValidPassword(password)) return LoginResult.Invalid;
        await using var db = await factory.CreateDbContextAsync();
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role)
            .SingleOrDefaultAsync(u => u.UserName == name);
        if (user == null || user.PasswordHash == "NOT_CONFIGURED") return LoginResult.Invalid;
        var role = RoleOf(user);
        if (role == AppRole.SignedOut) return LoginResult.Invalid;
        if (user.FailedLoginAttempts >= 5 && user.ModifiedAtUtc > DateTime.UtcNow.AddSeconds(-30))
            return LoginResult.Wait;
        var verified = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verified == PasswordVerificationResult.SuccessRehashNeeded)
            user.SetPasswordHash(hasher.HashPassword(user, password));
        user.RecordLogin(verified != PasswordVerificationResult.Failed);
        if (verified != PasswordVerificationResult.Failed)
            db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "Login", user.UserName, user.Id));
        await db.SaveChangesAsync();
        if (verified == PasswordVerificationResult.Failed) return LoginResult.Invalid;
        credential = user.PasswordHash;
        CurrentUserId = user.Id;
        CurrentUserName = user.UserName;
        CurrentRole = role;
        return LoginResult.Success;
    }
}
