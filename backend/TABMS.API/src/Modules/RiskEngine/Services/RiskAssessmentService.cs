namespace TABMS.API.Modules.RiskEngine.Services;

using Microsoft.EntityFrameworkCore;
using System.Globalization;
using TABMS.API.DomainEvents;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IRiskAssessmentService
{
    Task<RiskAssessmentDto> AssessAsync(AssessRiskRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<RiskAssessmentDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default);
}

public class RiskAssessmentService : IRiskAssessmentService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly ILogger<RiskAssessmentService> _logger;

    public RiskAssessmentService(
        TabmsDbContext dbContext,
        IDomainEventPublisher eventPublisher,
        ILogger<RiskAssessmentService> logger)
    {
        _dbContext = dbContext;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task<RiskAssessmentDto> AssessAsync(AssessRiskRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.ComplianceAssessments!)
                .ThenInclude(c => c.Deviations)
            .Include(t => t.Documents)
            .FirstOrDefaultAsync(t => t.Id == request.TenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {request.TenderId} not found");

        var latestCompliance = tender.ComplianceAssessments?
            .OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue)
            .FirstOrDefault();

        var deadlineStatus = await GetDeadlineExtractionStatusAsync(tender.Id, cancellationToken);

        var riskFactors = BuildRiskFactors(tender, latestCompliance, deadlineStatus);
        var overallRiskScore = riskFactors.Count == 0 ? 0 : riskFactors.Average(r => r.ExposureScore) * 10;
        overallRiskScore = Math.Min(overallRiskScore, 100);
        var riskLevel = MapRiskLevel(overallRiskScore);

        var assessment = await _dbContext.RiskAssessments
            .Include(r => r.RiskFactors)
            .Include(r => r.MitigationActions)
            .FirstOrDefaultAsync(r => r.TenderId == request.TenderId && !r.IsDeleted, cancellationToken);

        if (assessment == null)
        {
            assessment = new RiskAssessment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = request.TenderId,
                OverallRiskScore = overallRiskScore,
                RiskLevel = riskLevel,
                IdentifiedRiskCount = riskFactors.Count,
                CompletedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                RiskFactors = new List<RiskFactor>(),
                MitigationActions = new List<MitigationAction>()
            };

            await _dbContext.RiskAssessments.AddAsync(assessment, cancellationToken);
        }
        else
        {
            assessment.OverallRiskScore = overallRiskScore;
            assessment.RiskLevel = riskLevel;
            assessment.IdentifiedRiskCount = riskFactors.Count;
            assessment.CompletedAt = DateTime.UtcNow;
            assessment.UpdatedAt = DateTime.UtcNow;
            assessment.UpdatedBy = userId;

            var existingFactors = assessment.RiskFactors?.ToList() ?? new List<RiskFactor>();
            if (existingFactors.Count > 0)
            {
                _dbContext.RiskFactors.RemoveRange(existingFactors);
            }

            var existingMitigations = assessment.MitigationActions?.ToList() ?? new List<MitigationAction>();
            if (existingMitigations.Count > 0)
            {
                _dbContext.MitigationActions.RemoveRange(existingMitigations);
            }

            assessment.RiskFactors = new List<RiskFactor>();
            assessment.MitigationActions = new List<MitigationAction>();
        }

        foreach (var factor in riskFactors)
        {
            factor.Id = Guid.NewGuid();
            factor.RiskAssessmentId = assessment.Id;
            factor.TenantId = tenantId;
            factor.CreatedAt = DateTime.UtcNow;
            factor.CreatedBy = userId;

            assessment.RiskFactors!.Add(factor);

            assessment.MitigationActions!.Add(new MitigationAction
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                RiskAssessmentId = assessment.Id,
                RiskId = factor.Id.ToString(),
                ActionDescription = GetMitigationForCategory(factor.Category),
                Owner = "Bid Team",
                DueDate = DateTime.UtcNow.AddDays(7),
                Status = "Not Started",
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _eventPublisher.PublishAsync(new RiskAssessmentCompletedEvent
        {
            TenantId = tenantId,
            RiskAssessmentId = assessment.Id,
            TenderId = assessment.TenderId,
            OverallRiskScore = (decimal)assessment.OverallRiskScore,
            RiskLevel = assessment.RiskLevel,
            KeyRisks = (assessment.RiskFactors ?? new List<RiskFactor>())
                .Select(f => f.Category)
                .Distinct()
                .Take(5)
                .ToList()
        }, cancellationToken);

        _logger.LogInformation("Risk assessment completed. TenderId={TenderId}, RiskScore={RiskScore}", request.TenderId, overallRiskScore);

        return ToDto(assessment);
    }

    public async Task<RiskAssessmentDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        var assessment = await _dbContext.RiskAssessments
            .Include(r => r.RiskFactors)
            .Include(r => r.MitigationActions)
            .FirstOrDefaultAsync(r => r.TenderId == tenderId && !r.IsDeleted, cancellationToken);

        return assessment == null ? null : ToDto(assessment);
    }

    private static List<RiskFactor> BuildRiskFactors(Tender tender, ComplianceAssessment? compliance, string deadlineStatus)
    {
        var factors = new List<RiskFactor>();

        var hasExtractedDeadline = string.Equals(deadlineStatus, "Extracted", StringComparison.OrdinalIgnoreCase);
        var daysToDeadline = (tender.TenderDeadline - DateTime.UtcNow).TotalDays;
        if (!hasExtractedDeadline)
        {
            factors.Add(new RiskFactor
            {
                TenantId = string.Empty,
                RiskAssessmentId = Guid.Empty,
                Category = "Operational",
                Description = "Tender deadline could not be extracted with confidence. Timeline uncertainty remains high.",
                ImpactScore = 7,
                ProbabilityScore = 0.7
            });
        }
        else if (daysToDeadline < 7)
        {
            factors.Add(new RiskFactor
            {
                TenantId = string.Empty,
                RiskAssessmentId = Guid.Empty,
                Category = "Operational",
                Description = "Very limited time until tender deadline",
                ImpactScore = 8,
                ProbabilityScore = 0.8
            });
        }
        else if (daysToDeadline < 21)
        {
            factors.Add(new RiskFactor
            {
                TenantId = string.Empty,
                RiskAssessmentId = Guid.Empty,
                Category = "Operational",
                Description = "Moderate schedule pressure before tender deadline",
                ImpactScore = 6,
                ProbabilityScore = 0.6
            });
        }

        if ((tender.EstimatedBudget ?? 0) <= 0)
        {
            factors.Add(new RiskFactor
            {
                TenantId = string.Empty,
                RiskAssessmentId = Guid.Empty,
                Category = "Financial",
                Description = "Tender budget is missing or not validated",
                ImpactScore = 7,
                ProbabilityScore = 0.7
            });
        }

        if (!tender.Documents.Any(d => d.Status == "Parsed"))
        {
            factors.Add(new RiskFactor
            {
                TenantId = string.Empty,
                RiskAssessmentId = Guid.Empty,
                Category = "Technical",
                Description = "No parsed document available for complete analysis",
                ImpactScore = 7,
                ProbabilityScore = 0.75
            });
        }

        if (compliance != null)
        {
            if (!compliance.IsCompliant)
            {
                factors.Add(new RiskFactor
                {
                    TenantId = string.Empty,
                    RiskAssessmentId = Guid.Empty,
                    Category = "Legal",
                    Description = $"Compliance deviations detected: {compliance.DeviationCount}",
                    ImpactScore = 9,
                    ProbabilityScore = 0.8
                });
            }

            if (compliance.DeviationCount >= 3)
            {
                factors.Add(new RiskFactor
                {
                    TenantId = string.Empty,
                    RiskAssessmentId = Guid.Empty,
                    Category = "Commercial",
                    Description = "High number of deviations can impact bid competitiveness",
                    ImpactScore = 7,
                    ProbabilityScore = 0.65
                });
            }
        }

        if (factors.Count == 0)
        {
            factors.Add(new RiskFactor
            {
                TenantId = string.Empty,
                RiskAssessmentId = Guid.Empty,
                Category = "General",
                Description = "No significant risk indicators detected",
                ImpactScore = 2,
                ProbabilityScore = 0.2
            });
        }

        return factors;
    }

    private async Task<string> GetDeadlineExtractionStatusAsync(Guid tenderId, CancellationToken cancellationToken)
    {
        var latestParsedDocId = await _dbContext.Documents
            .Where(d => d.TenderId == tenderId && d.Status == "Parsed" && !d.IsDeleted)
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .Select(d => d.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestParsedDocId == Guid.Empty)
        {
            return "NotFound";
        }

        var value = await _dbContext.DocumentMetadata
            .Where(m => m.DocumentId == latestParsedDocId && !m.IsDeleted && m.Key == "DeadlineExtractionStatus")
            .Select(m => m.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(value) ? "NotFound" : value;
    }

    private static string MapRiskLevel(double score)
    {
        if (score >= 75) return "Critical";
        if (score >= 55) return "High";
        if (score >= 30) return "Medium";
        return "Low";
    }

    private static string GetMitigationForCategory(string category)
    {
        return category switch
        {
            "Legal" => "Review contractual deviations with legal team and update bid exceptions.",
            "Financial" => "Validate pricing assumptions and add contingency buffer.",
            "Operational" => "Create accelerated work plan and assign dedicated owners.",
            "Technical" => "Complete document parsing and technical clarifications before submission.",
            "Commercial" => "Revisit value proposition and pricing competitiveness.",
            _ => "Monitor risk and update mitigation plan during bid review."
        };
    }

    private static RiskAssessmentDto ToDto(RiskAssessment assessment)
    {
        var mitigationByRisk = (assessment.MitigationActions ?? new List<MitigationAction>())
            .GroupBy(m => m.RiskId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return new RiskAssessmentDto
        {
            Id = assessment.Id,
            TenderId = assessment.TenderId,
            OverallRiskScore = (decimal)assessment.OverallRiskScore,
            RiskLevel = assessment.RiskLevel,
            IdentifiedRiskCount = assessment.IdentifiedRiskCount,
            Status = assessment.CompletedAt.HasValue ? "Completed" : "Pending",
            CreatedAt = assessment.CreatedAt,
            UpdatedAt = assessment.UpdatedAt,
            CreatedBy = assessment.CreatedBy,
            RiskFactors = (assessment.RiskFactors ?? new List<RiskFactor>())
                .Select(f => new RiskFactorDto
                {
                    Id = f.Id,
                    RiskType = f.Category,
                    Description = f.Description,
                    LikelihoodScore = (decimal)f.ProbabilityScore,
                    ImpactScore = (decimal)(f.ImpactScore / 10.0),
                    RiskScore = (decimal)f.ExposureScore,
                    MitigationActions = mitigationByRisk.TryGetValue(f.Id.ToString(), out var actions)
                        ? actions.Select(a => new MitigationActionDto
                        {
                            Id = a.Id,
                            Action = a.ActionDescription,
                            Owner = a.Owner ?? "Bid Team",
                            DueDate = a.DueDate,
                            Status = a.Status
                        }).ToList()
                        : new List<MitigationActionDto>()
                })
                .ToList()
        };
    }
}
