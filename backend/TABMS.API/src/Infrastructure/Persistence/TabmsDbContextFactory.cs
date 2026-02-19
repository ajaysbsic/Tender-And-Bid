namespace TABMS.API.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Design-time DbContext factory used by EF tools to create migrations
/// without bootstrapping the full web host.
/// </summary>
public class TabmsDbContextFactory : IDesignTimeDbContextFactory<TabmsDbContext>
{
    public TabmsDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TabmsDbContext>();
        var connectionString = "Server=(localdb)\\mssqllocaldb;Database=TABMS_Dev;Trusted_Connection=true;TrustServerCertificate=true;";

        optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
            sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null));

        return new TabmsDbContext(optionsBuilder.Options, new HttpContextAccessor(), NullLogger<TabmsDbContext>.Instance);
    }
}
