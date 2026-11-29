using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StoreManagement.Infrastructure.Persistence;

public sealed class StoreDbContextFactory : IDesignTimeDbContextFactory<StoreDbContext>
{
    public StoreDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=StoreManagement;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new StoreDbContext(options);
    }
}
