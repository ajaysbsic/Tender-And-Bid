namespace TABMS.API.AI.RuleEngine;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IRuleEngineService
{
    Task<List<RuleDefinitionDto>> GetRulesAsync(string? ruleSet, CancellationToken cancellationToken = default);
    Task<RuleDefinitionDto> UpsertRuleAsync(UpsertRuleRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<bool> ToggleRuleAsync(Guid ruleDbId, bool isActive, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<bool> EvaluateRuleAsync(string ruleExpression, Dictionary<string, object> context, CancellationToken cancellationToken = default);
}

public class RuleEngineService : IRuleEngineService
{
    private readonly TabmsDbContext _dbContext;
    private readonly ILogger<RuleEngineService> _logger;

    public RuleEngineService(TabmsDbContext dbContext, ILogger<RuleEngineService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<List<RuleDefinitionDto>> GetRulesAsync(string? ruleSet, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.RuleDefinitions.AsQueryable().Where(r => !r.IsDeleted);
        if (!string.IsNullOrWhiteSpace(ruleSet))
        {
            query = query.Where(r => r.RuleSet == ruleSet);
        }

        return await query
            .OrderBy(r => r.RuleSet)
            .ThenBy(r => r.RuleId)
            .Select(r => new RuleDefinitionDto
            {
                Id = r.Id,
                RuleId = r.RuleId,
                RuleSet = r.RuleSet,
                Description = r.Description,
                RuleExpression = r.RuleExpression,
                Severity = r.Severity,
                Applicability = r.Applicability,
                CostImpact = r.CostImpact,
                IsActive = r.IsActive,
                Version = r.Version,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                CreatedBy = r.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<RuleDefinitionDto> UpsertRuleAsync(UpsertRuleRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var rule = await _dbContext.RuleDefinitions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.RuleId == request.RuleId && r.RuleSet == request.RuleSet && r.TenantId == tenantId && !r.IsDeleted, cancellationToken);

        if (rule == null)
        {
            rule = new RuleDefinition
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                RuleId = request.RuleId,
                RuleSet = request.RuleSet,
                Description = request.Description,
                RuleExpression = request.RuleExpression,
                Severity = request.Severity,
                Applicability = request.Applicability,
                CostImpact = request.CostImpact,
                IsActive = request.IsActive,
                Version = 1,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _dbContext.RuleDefinitions.AddAsync(rule, cancellationToken);
        }
        else
        {
            rule.Description = request.Description;
            rule.RuleExpression = request.RuleExpression;
            rule.Severity = request.Severity;
            rule.Applicability = request.Applicability;
            rule.CostImpact = request.CostImpact;
            rule.IsActive = request.IsActive;
            rule.Version += 1;
            rule.UpdatedAt = DateTime.UtcNow;
            rule.UpdatedBy = userId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rule upserted. RuleId: {RuleId}, RuleSet: {RuleSet}, TenantId: {TenantId}", request.RuleId, request.RuleSet, tenantId);

        return new RuleDefinitionDto
        {
            Id = rule.Id,
            RuleId = rule.RuleId,
            RuleSet = rule.RuleSet,
            Description = rule.Description,
            RuleExpression = rule.RuleExpression,
            Severity = rule.Severity,
            Applicability = rule.Applicability,
            CostImpact = rule.CostImpact,
            IsActive = rule.IsActive,
            Version = rule.Version,
            CreatedAt = rule.CreatedAt,
            UpdatedAt = rule.UpdatedAt,
            CreatedBy = rule.CreatedBy
        };
    }

    public async Task<bool> ToggleRuleAsync(Guid ruleDbId, bool isActive, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var rule = await _dbContext.RuleDefinitions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == ruleDbId && r.TenantId == tenantId && !r.IsDeleted, cancellationToken);

        if (rule == null)
        {
            return false;
        }

        rule.IsActive = isActive;
        rule.UpdatedAt = DateTime.UtcNow;
        rule.UpdatedBy = userId;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<bool> EvaluateRuleAsync(string ruleExpression, Dictionary<string, object> context, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ruleExpression))
        {
            return Task.FromResult(false);
        }

        try
        {
            if (ruleExpression.Equals("true", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(true);
            }

            if (ruleExpression.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(false);
            }

            var key = ruleExpression.Replace("context.", string.Empty, StringComparison.OrdinalIgnoreCase);
            var exists = context.ContainsKey(key) && context[key] != null;
            return Task.FromResult(exists);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }
}
