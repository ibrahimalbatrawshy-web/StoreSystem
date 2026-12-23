using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StoreManagement.Infrastructure.Persistence;

public sealed class StoreDbContextFactory : IDesignTimeDbContextFactory<StoreDbContext>
{
    public StoreDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("STOREMANAGEMENT_CONNECTION_STRING");
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseSqlServer(string.IsNullOrWhiteSpace(connectionString)
                ? "Server=(localdb)\\mssqllocaldb;Database=StoreManagement;Trusted_Connection=True;TrustServerCertificate=True"
                : connectionString)
            .Options;
        return new StoreDbContext(options);
    }
}
