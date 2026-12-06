using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StoreManagement.Domain.Cash;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Persistence.Application.Services;

public static class CashDrawer
{
    public static IQueryable<CashSession> OpenSessions(StoreDbContext db) =>
        db.CashSessions.Where(session => session.Status == CashSessionStatus.Open
            && session.CashRegister.IsDefault && session.CashRegister.IsActive);

    public static IQueryable<CashTransaction> ShiftMovements(StoreDbContext db, long sessionId) =>
        db.CashTransactions.Where(t => t.CashSessionId == sessionId && t.TransactionType != CashTransactionType.Opening);

    internal static async Task<IDbContextTransaction?> BeginPostingAsync(
        StoreDbContext db, CancellationToken cancellationToken) =>
        db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;
}
