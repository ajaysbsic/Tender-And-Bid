namespace TABMS.API.Modules.Audit.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;

public interface IAuditService
{
    Task<List<AuditLogDto>> GetLogsAsync(int take = 100, string? eventType = null, string? entityType = null, CancellationToken cancellationToken = default);
    Task<AuditLogDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}

public class AuditService : IAuditService
{
    private readonly TabmsDbContext _dbContext;

    public AuditService(TabmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<AuditLogDto>> GetLogsAsync(int take = 100, string? eventType = null, string? entityType = null, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AuditLogs
            .Where(a => !a.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(eventType))
        {
            query = query.Where(a => a.EventType == eventType);
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            query = query.Where(a => a.EntityType == entityType);
        }

        return await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(take, 1, 500))
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                EventType = a.EventType,
                UserId = a.UserId,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                Details = a.Details,
                ImpactedEntity = a.ImpactedEntity,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt,
                CreatedBy = a.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<AuditLogDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.AuditLogs
            .Where(a => a.Id == id && !a.IsDeleted)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                EventType = a.EventType,
                UserId = a.UserId,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                Details = a.Details,
                ImpactedEntity = a.ImpactedEntity,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt,
                CreatedBy = a.CreatedBy
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
