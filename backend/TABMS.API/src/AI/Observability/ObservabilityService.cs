namespace TABMS.API.AI.Observability;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IObservabilityService
{
    Task<List<AuditLogDto>> GetAuditLogsAsync(int take = 100, CancellationToken cancellationToken = default);
    Task<List<AIDecisionLogDto>> GetAIDecisionLogsAsync(int take = 100, CancellationToken cancellationToken = default);
    Task LogAuditAsync(string tenantId, string eventType, string? userId, string? entityType, string? entityId, string? details, CancellationToken cancellationToken = default);
}

public class ObservabilityService : IObservabilityService
{
    private readonly TabmsDbContext _dbContext;

    public ObservabilityService(TabmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<AuditLogDto>> GetAuditLogsAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        return await _dbContext.AuditLogs
            .Where(a => !a.IsDeleted)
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

    public async Task<List<AIDecisionLogDto>> GetAIDecisionLogsAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        return await _dbContext.AIDecisionLogs
            .Where(l => !l.IsDeleted)
            .OrderByDescending(l => l.CreatedAt)
            .Take(Math.Clamp(take, 1, 500))
            .Select(l => new AIDecisionLogDto
            {
                Id = l.Id,
                UseCase = l.UseCase,
                Prompt = l.Prompt,
                Response = l.Response,
                ConfidenceScore = l.ConfidenceScore,
                TokensUsed = l.TokensUsed,
                PromptVersion = l.PromptVersion,
                Model = l.Model,
                FeedbackRating = l.FeedbackRating,
                Cost = l.Cost,
                CreatedAt = l.CreatedAt,
                UpdatedAt = l.UpdatedAt,
                CreatedBy = l.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }

    public async Task LogAuditAsync(string tenantId, string eventType, string? userId, string? entityType, string? entityId, string? details, CancellationToken cancellationToken = default)
    {
        await _dbContext.AuditLogs.AddAsync(new AuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EventType = eventType,
            UserId = userId,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            ImpactedEntity = entityType,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId ?? "system"
        }, cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
