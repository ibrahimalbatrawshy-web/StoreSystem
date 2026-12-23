using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StoreManagement.Domain.Catalog;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Persistence.Tests;

internal sealed class TestDbContextFactory(StoreDbContextFixture fixture) : IDbContextFactory<StoreDbContext>
{
    public StoreDbContext CreateDbContext() => fixture.CreateContext();
}
