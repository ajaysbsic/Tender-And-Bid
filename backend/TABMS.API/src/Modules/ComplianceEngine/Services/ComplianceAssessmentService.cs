namespace TABMS.API.Modules.ComplianceEngine.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.DomainEvents;
using TABMS.API.AI.RuleEngine;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IComplianceAssessmentService
{
    Task<ComplianceAssessmentDto> AssessAsync(AssessComplianceRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<ComplianceAssessmentDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default);
}

public class ComplianceAssessmentService : IComplianceAssessmentService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IRuleEngineService _ruleEngineService;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly ILogger<ComplianceAssessmentService> _logger;

    public ComplianceAssessmentService(
        TabmsDbContext dbContext,
        IRuleEngineService ruleEngineService,
        IDomainEventPublisher eventPublisher,
        ILogger<ComplianceAssessmentService> logger)
    {
        _dbContext = dbContext;
        _ruleEngineService = ruleEngineService;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task<ComplianceAssessmentDto> AssessAsync(AssessComplianceRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.Documents)
            .FirstOrDefaultAsync(t => t.Id == request.TenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {request.TenderId} not found");

        var rules = await _dbContext.RuleDefinitions
            .Where(r => !r.IsDeleted && r.IsActive && r.RuleSet == (request.RuleSet ?? "DEFAULT"))
            .OrderBy(r => r.RuleId)
            .ToListAsync(cancellationToken);

        var context = BuildContext(tender);

        var deviations = new List<Deviation>();
        var passedRules = 0;

        foreach (var rule in rules)
        {
            var passed = await _ruleEngineService.EvaluateRuleAsync(rule.RuleExpression, context, cancellationToken);
            if (passed)
            {
                passedRules++;
                continue;
            }

            deviations.Add(new Deviation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ComplianceAssessmentId = Guid.Empty,
                RuleId = rule.RuleId,
                Description = rule.Description,
                Severity = rule.Severity,
                CostImpact = rule.CostImpact ?? 0,
                MitigationPath = $"Review and satisfy rule: {rule.RuleId}",
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            });
        }

        var complianceScore = rules.Count == 0 ? 100 : (double)passedRules / rules.Count * 100;

        var assessment = await _dbContext.ComplianceAssessments
            .Include(c => c.Deviations)
            .FirstOrDefaultAsync(c => c.TenderId == request.TenderId && !c.IsDeleted, cancellationToken);

        if (assessment == null)
        {
            assessment = new ComplianceAssessment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = request.TenderId,
                RuleSet = request.RuleSet ?? "DEFAULT",
                ComplianceScore = complianceScore,
                IsCompliant = deviations.Count == 0,
                DeviationCount = deviations.Count,
                CompletedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                Deviations = new List<Deviation>()
            };

            await _dbContext.ComplianceAssessments.AddAsync(assessment, cancellationToken);
        }
        else
        {
            assessment.RuleSet = request.RuleSet ?? "DEFAULT";
            assessment.ComplianceScore = complianceScore;
            assessment.IsCompliant = deviations.Count == 0;
            assessment.DeviationCount = deviations.Count;
            assessment.CompletedAt = DateTime.UtcNow;
            assessment.UpdatedAt = DateTime.UtcNow;
            assessment.UpdatedBy = userId;

            var existing = assessment.Deviations?.ToList() ?? new List<Deviation>();
            if (existing.Count > 0)
            {
                _dbContext.Deviations.RemoveRange(existing);
            }

            assessment.Deviations = new List<Deviation>();
        }

        foreach (var deviation in deviations)
        {
            deviation.ComplianceAssessmentId = assessment.Id;
            assessment.Deviations!.Add(deviation);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (deviations.Count > 0)
        {
            await _eventPublisher.PublishAsync(new DeviationsFoundEvent
            {
                TenantId = tenantId,
                ComplianceCheckId = assessment.Id,
                TenderId = request.TenderId,
                DeviationCount = deviations.Count,
                Deviations = deviations.Select(d => d.RuleId).ToList()
            }, cancellationToken);
        }

        _logger.LogInformation("Compliance assessment completed. TenderId={TenderId}, Score={Score}", request.TenderId, complianceScore);

        return ToDto(assessment);
    }

    public async Task<ComplianceAssessmentDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        var assessment = await _dbContext.ComplianceAssessments
            .Include(c => c.Deviations)
            .FirstOrDefaultAsync(c => c.TenderId == tenderId && !c.IsDeleted, cancellationToken);

        return assessment == null ? null : ToDto(assessment);
    }

    private static Dictionary<string, object> BuildContext(Tender tender)
    {
        var combinedText = string.Join(" ", tender.Documents.Where(d => !string.IsNullOrWhiteSpace(d.ExtractedText)).Select(d => d.ExtractedText));

        return new Dictionary<string, object>
        {
            ["TenderId"] = tender.Id,
            ["CountryCode"] = tender.CountryCode ?? string.Empty,
            ["Industry"] = tender.Industry ?? string.Empty,
            ["HasParsedDocuments"] = tender.Documents.Any(d => d.Status == "Parsed"),
            ["CombinedText"] = combinedText
        };
    }

    private static ComplianceAssessmentDto ToDto(ComplianceAssessment assessment)
    {
        return new ComplianceAssessmentDto
        {
            Id = assessment.Id,
            TenderId = assessment.TenderId,
            ComplianceScore = (decimal)assessment.ComplianceScore,
            IsCompliant = assessment.IsCompliant,
            Status = assessment.CompletedAt.HasValue ? "Completed" : "Pending",
            DeviationCount = assessment.DeviationCount,
            CreatedAt = assessment.CreatedAt,
            UpdatedAt = assessment.UpdatedAt,
            CreatedBy = assessment.CreatedBy,
            Deviations = assessment.Deviations?.Select(d => new DeviationDto
            {
                Id = d.Id,
                RuleId = d.RuleId,
                Description = d.Description,
                Severity = d.Severity,
                CostImpact = d.CostImpact,
                MitigationPath = d.MitigationPath
            }).ToList() ?? new List<DeviationDto>()
        };
    }
}
