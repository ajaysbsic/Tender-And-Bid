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
        _logger.LogInformation("Bootstrap seed ensured for tenant {TenantId} and admin {AdminEmail}", tenantId, adminEmail);
    }
}
