using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Sales;
using StoreManagement.Domain.Security;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Persistence.Application.Services;

public sealed record StaffRow(long Id, string Name, AppRole Role, bool Enabled, int Invoices, decimal Gross, decimal Refunds, byte[] Version)
{
    public decimal Net => Gross - Refunds;
    public bool Editable => Id != 1 && Role is AppRole.Cashier or AppRole.Manager;
}

public sealed record ActivityRow(DateTime Time, string Actor, string Action, string? Reference, string? Reason);

public sealed class StaffService(IDbContextFactory<StoreDbContext> factory, AuthorizationService auth)
{
    public bool IsOwner => auth.IsInRole(AppRole.Admin);

    public async Task<List<StaffRow>> ListAsync()
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(ListAsync));
        await using var db = await factory.CreateDbContextAsync();
        var invoices = db.SalesInvoices.Where(i => i.CreatedByUserId != null &&
            (i.Status == SalesDocumentStatus.Posted || i.Status == SalesDocumentStatus.Returned));
        var totals = await invoices.GroupBy(i => i.CreatedByUserId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count(), Gross = g.Sum(i => i.GrandTotal) })
            .ToDictionaryAsync(x => x.Id);
        var refunds = await (from r in db.SalesReturns
            join i in invoices on r.OriginalSalesInvoiceId equals i.Id
            where r.Status == SalesDocumentStatus.Posted
            group r by i.CreatedByUserId!.Value into g
            select new { Id = g.Key, Amount = g.Sum(r => r.GrandTotal) }).ToDictionaryAsync(x => x.Id);
        var users = await db.Users.AsNoTracking().Include(u => u.UserRoles).ThenInclude(r => r.Role)
            .OrderBy(u => u.UserName).ToListAsync();
        return users.Select(u =>
        {
            var total = totals.GetValueOrDefault(u.Id);
            var role = u.UserRoles.Select(r => r.Role.Code switch
            {
                "ADMIN" => AppRole.Admin, "MANAGER" => AppRole.Manager, "CASHIER" => AppRole.Cashier, _ => AppRole.SignedOut
            }).DefaultIfEmpty().Max();
            return new StaffRow(u.Id, u.UserName, role, AuthorizationService.RoleOf(u) != AppRole.SignedOut,
                total?.Count ?? 0, total?.Gross ?? 0, refunds.GetValueOrDefault(u.Id)?.Amount ?? 0, u.RowVersion);
        }).ToList();
    }

    public async Task<List<ActivityRow>> ActivityAsync()
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(ActivityAsync));
        await using var db = await factory.CreateDbContextAsync();
        var entries = await (from a in db.AuditEntries join u in db.Users on a.UserId equals u.Id
            where a.EntityName == "Desktop"
            orderby a.Id descending
            select new { a.OccurredAtUtc, u.UserName, a.Action, a.EntityId,
                Details = a.Action == "StockCount" ? a.NewValuesJson : null }).Take(250).ToListAsync();
        return entries.Select(a => new ActivityRow(DateTime.SpecifyKind(a.OccurredAtUtc, DateTimeKind.Utc).ToLocalTime(),
            a.UserName, a.Action, a.EntityId, ReadReason(a.Details))).ToList();
    }

    private static string? ReadReason(string? json)
    {
        if (json == null) return null;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("Reason", out var value) &&
                value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    public async Task SaveAsync(StaffRow? original, string name, AppRole role, bool enabled, string password)
    {
        await auth.EnsureCurrentAsync(AppRole.Admin, nameof(SaveAsync));
        name = name.Trim();
        if (role is not (AppRole.Cashier or AppRole.Manager) || name.Length is < 1 or > 50 ||
            name.Any(char.IsControl) || ((original == null || password.Length > 0) && !AuthorizationService.ValidPassword(password)))
            throw new ArgumentException("Invalid account");
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await CashDrawer.BeginPostingAsync(db, default);
        var code = role == AppRole.Manager ? "MANAGER" : "CASHIER";
        var target = await db.Roles.SingleOrDefaultAsync(r => r.Code == code) ?? new Role(code, role.ToString(), true);
        if (!target.IsActive) throw new InvalidOperationException();
        User user;
        void Log(string action) => db.AuditEntries.Add(new AuditEntry("Desktop", action, name, auth.CurrentUserId));
        if (original == null)
        {
            if (await db.Users.AnyAsync(u => u.UserName == name)) throw new ArgumentException("Duplicate account");
            user = new User(name, name, "NOT_CONFIGURED");
            db.UserRoles.Add(new UserRole(user, target, auth.CurrentUserId));
            Log(role == AppRole.Manager ? "CreateManager" : "CreateCashier");
        }
        else
        {
            user = await db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role).SingleAsync(u => u.Id == original.Id);
            var current = user.UserRoles.Single();
            if (user.Id == 1 || user.Id == auth.CurrentUserId || user.UserName != name ||
                current.Role.Code is not ("MANAGER" or "CASHIER") ||
                (name.Equals("cashier", StringComparison.OrdinalIgnoreCase) && role != AppRole.Cashier))
                throw new UnauthorizedAccessException();
            if (!user.RowVersion.SequenceEqual(original.Version)) throw new DbUpdateConcurrencyException();
            if (current.Role.Code != code)
            {
                db.UserRoles.Remove(current);
                db.UserRoles.Add(new UserRole(user, target, auth.CurrentUserId));
                Log(role == AppRole.Manager ? "MakeManager" : "MakeCashier");
            }
            if (password.Length > 0) Log("ResetPassword");
        }
        if (user.IsActive != enabled)
        {
            db.Entry(user).Property(u => u.IsActive).CurrentValue = enabled;
            Log(enabled ? "Enable" : "Disable");
        }
        if (password.Length > 0) user.SetPasswordHash(new PasswordHasher<User>().HashPassword(user, password));
        db.Entry(user).Property(u => u.ModifiedAtUtc).CurrentValue = DateTime.UtcNow;
        db.Entry(user).Property(u => u.ModifiedByUserId).CurrentValue = auth.CurrentUserId;
        await db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
    }
}
