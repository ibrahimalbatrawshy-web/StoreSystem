using Microsoft.EntityFrameworkCore;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Persistence.Tests;

internal sealed class StoreDbContextFixture : IDisposable
{
    private readonly string _databaseName = $"StoreManagementTests-{Guid.NewGuid():N}";
    private readonly DbContextOptions<StoreDbContext> _options;

    public StoreDbContextFixture()
    {
        _options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseInMemoryDatabase(_databaseName)
            .EnableDetailedErrors()
            .Options;
    }

    public StoreDbContext CreateContext() => new(_options);

    public StoreDbContext CreateInitializedContext()
    {
        return CreateContext();
    }

    public void Dispose()
    {
        using var context = CreateContext();
        context.Database.EnsureDeleted();
    }
}
