namespace TABMS.API.Modules.Auth;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.Models;

public interface ITenantAdminBootstrapService
{
    Task EnsureSeedDataAsync(CancellationToken cancellationToken = default);
}

public class TenantAdminBootstrapService : ITenantAdminBootstrapService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TenantAdminBootstrapService> _logger;

    public TenantAdminBootstrapService(
        TabmsDbContext dbContext,
        IPasswordHasher<User> passwordHasher,
        IConfiguration configuration,
        ILogger<TenantAdminBootstrapService> logger)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task EnsureSeedDataAsync(CancellationToken cancellationToken = default)
    {
        var enabled = bool.TryParse(_configuration["Bootstrap:Enabled"], out var isEnabled) && isEnabled;
        if (!enabled)
        {
            return;
        }

        var tenantId = _configuration["Bootstrap:TenantId"] ?? "tenant-dev";
        var adminEmail = _configuration["Bootstrap:AdminEmail"] ?? "admin@tabms.local";
        var adminPassword = _configuration["Bootstrap:AdminPassword"] ?? "Admin@12345";
        var adminRoleName = _configuration["Bootstrap:AdminRoleName"] ?? "Admin";

        var role = await _dbContext.Roles
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Name == adminRoleName && !r.IsDeleted, cancellationToken);

        if (role == null)
        {
            role = new Role
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = adminRoleName,
                Description = "Seeded admin role",
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "bootstrap"
            };
            await _dbContext.Roles.AddAsync(role, cancellationToken);
        }

        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Email == adminEmail && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),
                Email = adminEmail,
                FirstName = "TABMS",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "bootstrap",
                PasswordHash = string.Empty
            };

            user.PasswordHash = _passwordHasher.HashPassword(user, adminPassword);
            await _dbContext.Users.AddAsync(user, cancellationToken);
        }

        var linkExists = await _dbContext.UserRoles
            .IgnoreQueryFilters()
            .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id && ur.TenantId == tenantId && !ur.IsDeleted, cancellationToken);

        if (!linkExists)
        {
            await _dbContext.UserRoles.AddAsync(new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                RoleId = role.Id,
                TenantId = tenantId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "bootstrap"
            }, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await EnsureSaudiWinnerSeedDataAsync(tenantId, cancellationToken);
        _logger.LogInformation("Bootstrap seed ensured for tenant {TenantId} and admin {AdminEmail}", tenantId, adminEmail);
    }

    private async Task EnsureSaudiWinnerSeedDataAsync(string tenantId, CancellationToken cancellationToken)
    {
        var enabled = !bool.TryParse(_configuration["Bootstrap:SeedSaudiWinners"], out var parsed) || parsed;
        if (!enabled)
        {
            return;
        }

        var hasSaudiWinners = await _dbContext.Tenders
            .IgnoreQueryFilters()
            .AnyAsync(t => t.TenantId == tenantId
                           && !t.IsDeleted
                           && (t.CountryCode ?? string.Empty).ToUpper() == "SA"
                           && (t.Status == "Won" || t.Status == "Awarded"), cancellationToken);

        if (hasSaudiWinners)
        {
            return;
        }

        var seeds = new[]
        {
            new { Project = "Riyadh Grid Upgrade Phase 1", Industry = "Energy", Company = "Najd Power Systems", DaysAgo = 120 },
            new { Project = "Jeddah Water Automation", Industry = "Water", Company = "RedSea InfraTech", DaysAgo = 95 },
            new { Project = "Dammam Smart Terminal Revamp", Industry = "Logistics", Company = "Gulf Axis Engineering", DaysAgo = 85 },
            new { Project = "Madinah Hospital Automation", Industry = "Healthcare", Company = "Najd Power Systems", DaysAgo = 70 },
            new { Project = "NEOM Fiber Backbone Lot 2", Industry = "Telecom", Company = "Desert Link Networks", DaysAgo = 55 },
            new { Project = "Riyadh ITS Corridor Package B", Industry = "Transport", Company = "RedSea InfraTech", DaysAgo = 42 }
        };

        foreach (var item in seeds)
        {
            await _dbContext.Tenders.AddAsync(new Tender
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ProjectName = item.Project,
                Description = $"Seeded Saudi awarded project for LOTAM baseline ({item.Company}).",
                EstimatedBudget = 10_000_000m,
                TenderDeadline = DateTime.UtcNow.AddDays(item.DaysAgo * -1),
                Status = "Won",
                Industry = item.Industry,
                CountryCode = "SA",
                CreatedAt = DateTime.UtcNow.AddDays((item.DaysAgo + 10) * -1),
                CreatedBy = item.Company
            }, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Seeded {Count} Saudi winner tenders for LOTAM baseline. TenantId={TenantId}", seeds.Length, tenantId);
    }
}
