namespace TABMS.API.AI.FeatureFlags;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IFeatureToggleService
{
    Task<List<FeatureFlagDto>> GetFlagsAsync(CancellationToken cancellationToken = default);
    Task<FeatureFlagDto> UpsertFlagAsync(UpsertFeatureFlagRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
}

public class FeatureToggleService : IFeatureToggleService
{
    private readonly TabmsDbContext _dbContext;
    private readonly ILogger<FeatureToggleService> _logger;

    public FeatureToggleService(TabmsDbContext dbContext, ILogger<FeatureToggleService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<List<FeatureFlagDto>> GetFlagsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.FeatureFlags
            .Where(f => !f.IsDeleted)
            .OrderBy(f => f.FeatureName)
            .Select(f => new FeatureFlagDto
            {
                Id = f.Id,
                FeatureName = f.FeatureName,
                Description = f.Description,
                IsEnabled = f.IsEnabled,
                Rollout = f.Rollout,
                RolloutPercentage = f.RolloutPercentage,
                AllowedUsers = f.AllowedUsers,
                CreatedAt = f.CreatedAt,
                UpdatedAt = f.UpdatedAt,
                CreatedBy = f.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<FeatureFlagDto> UpsertFlagAsync(UpsertFeatureFlagRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var flag = await _dbContext.FeatureFlags
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.FeatureName == request.FeatureName && f.TenantId == tenantId && !f.IsDeleted, cancellationToken);

        if (flag == null)
        {
            flag = new FeatureFlag
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FeatureName = request.FeatureName,
                Description = request.Description,
                IsEnabled = request.IsEnabled,
                Rollout = request.Rollout,
                RolloutPercentage = request.RolloutPercentage,
                AllowedUsers = request.AllowedUsers,
                ActivatedAt = request.IsEnabled ? DateTime.UtcNow : null,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _dbContext.FeatureFlags.AddAsync(flag, cancellationToken);
        }
        else
        {
            var wasEnabled = flag.IsEnabled;
            flag.Description = request.Description;
            flag.IsEnabled = request.IsEnabled;
            flag.Rollout = request.Rollout;
            flag.RolloutPercentage = request.RolloutPercentage;
            flag.AllowedUsers = request.AllowedUsers;
            flag.ActivatedAt = !wasEnabled && request.IsEnabled ? DateTime.UtcNow : flag.ActivatedAt;
            flag.DeactivatedAt = wasEnabled && !request.IsEnabled ? DateTime.UtcNow : flag.DeactivatedAt;
            flag.UpdatedAt = DateTime.UtcNow;
            flag.UpdatedBy = userId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Feature flag upserted: {FeatureName} for tenant {TenantId}", request.FeatureName, tenantId);

        return new FeatureFlagDto
        {
            Id = flag.Id,
            FeatureName = flag.FeatureName,
            Description = flag.Description,
            IsEnabled = flag.IsEnabled,
            Rollout = flag.Rollout,
            RolloutPercentage = flag.RolloutPercentage,
            AllowedUsers = flag.AllowedUsers,
            CreatedAt = flag.CreatedAt,
            UpdatedAt = flag.UpdatedAt,
            CreatedBy = flag.CreatedBy
        };
    }
}
