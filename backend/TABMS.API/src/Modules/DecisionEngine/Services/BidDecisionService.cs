namespace TABMS.API.Modules.DecisionEngine.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.DomainEvents;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IBidDecisionService
{
    Task<BidDecisionDto> MakeDecisionAsync(MakeBidDecisionRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<BidDecisionDto> GenerateRecommendationAsync(Guid tenderId, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<BidDecisionDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default);
}

public class BidDecisionService : IBidDecisionService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly ILogger<BidDecisionService> _logger;

    public BidDecisionService(
        TabmsDbContext dbContext,
        IDomainEventPublisher eventPublisher,
        ILogger<BidDecisionService> logger)
    {
        _dbContext = dbContext;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task<BidDecisionDto> MakeDecisionAsync(MakeBidDecisionRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.CostSheets!)
            .Include(t => t.RiskAssessments!)
            .Include(t => t.ComplianceAssessments!)
            .FirstOrDefaultAsync(t => t.Id == request.TenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {request.TenderId} not found");

        var deadlineStatus = await GetDeadlineExtractionStatusAsync(tender.Id, cancellationToken);
        var score = CalculateOverallScore(tender, deadlineStatus);
        var winProbability = CalculateWinProbability(score, tender);
        var recommendation = request.Recommendation;

        var decision = await UpsertDecisionAsync(
            tender,
            tenantId,
            userId,
            recommendation,
            score,
            winProbability,
            request.Justification,
            cancellationToken);

        await PublishDecisionEventAsync(decision, tenantId, cancellationToken);

        _logger.LogInformation("Manual bid decision saved. TenderId={TenderId}, Recommendation={Recommendation}", request.TenderId, recommendation);
        return ToDto(decision);
    }

    public async Task<BidDecisionDto> GenerateRecommendationAsync(Guid tenderId, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.CostSheets!)
            .Include(t => t.RiskAssessments!)
            .Include(t => t.ComplianceAssessments!)
            .FirstOrDefaultAsync(t => t.Id == tenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {tenderId} not found");

        var deadlineStatus = await GetDeadlineExtractionStatusAsync(tender.Id, cancellationToken);
        var score = CalculateOverallScore(tender, deadlineStatus);
        var winProbability = CalculateWinProbability(score, tender);
        var recommendation = score >= 70 ? "Bid" : score >= 50 ? "Hold" : "No Bid";
        var justification = BuildJustification(tender, score, winProbability, deadlineStatus);

        var decision = await UpsertDecisionAsync(
            tender,
            tenantId,
            userId,
            recommendation,
            score,
            winProbability,
            justification,
            cancellationToken);

        await PublishDecisionEventAsync(decision, tenantId, cancellationToken);

        _logger.LogInformation("Auto bid recommendation generated. TenderId={TenderId}, Recommendation={Recommendation}, Score={Score}",
            tenderId, recommendation, score);

        return ToDto(decision);
    }

    public async Task<BidDecisionDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        var decision = await _dbContext.BidDecisions
            .Include(d => d.ScoringFactors)
            .FirstOrDefaultAsync(d => d.TenderId == tenderId && !d.IsDeleted, cancellationToken);

        return decision == null ? null : ToDto(decision);
    }

    private async Task<BidDecision> UpsertDecisionAsync(
        Tender tender,
        string tenantId,
        string userId,
        string recommendation,
        double score,
        double winProbability,
        string? justification,
        CancellationToken cancellationToken)
    {
        var decision = await _dbContext.BidDecisions
            .Include(d => d.ScoringFactors)
            .FirstOrDefaultAsync(d => d.TenderId == tender.Id && !d.IsDeleted, cancellationToken);

        if (decision == null)
        {
            decision = new BidDecision
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = tender.Id,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                ScoringFactors = new List<ScoringFactor>()
            };

            await _dbContext.BidDecisions.AddAsync(decision, cancellationToken);
        }
        else
        {
            var existingFactors = decision.ScoringFactors?.ToList() ?? new List<ScoringFactor>();
            if (existingFactors.Count > 0)
            {
                _dbContext.ScoringFactors.RemoveRange(existingFactors);
            }

            decision.ScoringFactors = new List<ScoringFactor>();
            decision.UpdatedAt = DateTime.UtcNow;
            decision.UpdatedBy = userId;
        }

        decision.Recommendation = recommendation;
        decision.OverallScore = score;
        decision.WinProbability = winProbability;
        decision.Justification = justification;
        decision.DecisionDate = DateTime.UtcNow;
        decision.DecidedBy = userId;

        var deadlineStatus = await GetDeadlineExtractionStatusAsync(tender.Id, cancellationToken);
        foreach (var factor in BuildScoringFactors(tender, decision.Id, tenantId, userId, deadlineStatus))
        {
            decision.ScoringFactors!.Add(factor);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return decision;
    }

    private async Task PublishDecisionEventAsync(BidDecision decision, string tenantId, CancellationToken cancellationToken)
    {
        await _eventPublisher.PublishAsync(new BidDecisionMadeEvent
        {
            TenantId = tenantId,
            BidDecisionId = decision.Id,
            TenderId = decision.TenderId,
            Decision = decision.Recommendation,
            OverallScore = (decimal)decision.OverallScore,
            WinProbability = (decimal)decision.WinProbability,
            Justification = decision.Justification
        }, cancellationToken);
    }

    private static double CalculateOverallScore(Tender tender, string deadlineStatus)
    {
        var latestRisk = tender.RiskAssessments?.OrderByDescending(r => r.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCompliance = tender.ComplianceAssessments?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCost = tender.CostSheets?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();

        var riskComponent = latestRisk == null ? 50 : Math.Max(0, 100 - latestRisk.OverallRiskScore);
        var complianceComponent = latestCompliance == null ? 60 : latestCompliance.ComplianceScore;

        double costComponent = 60;
        if (latestCost != null && (tender.EstimatedBudget ?? 0) > 0)
        {
            var budget = (double)tender.EstimatedBudget!.Value;
            var proposed = (double)latestCost.ProposedBidPrice;
            var variancePct = budget <= 0 ? 0 : Math.Abs(proposed - budget) / budget * 100;
            costComponent = Math.Max(0, 100 - variancePct);
        }

        var hasExtractedDeadline = string.Equals(deadlineStatus, "Extracted", StringComparison.OrdinalIgnoreCase);
        var deadlineDays = (tender.TenderDeadline - DateTime.UtcNow).TotalDays;
        var timelineComponent = !hasExtractedDeadline
            ? 55
            : deadlineDays < 7 ? 30 : deadlineDays < 21 ? 60 : 85;

        var weighted = (riskComponent * 0.35) + (complianceComponent * 0.30) + (costComponent * 0.20) + (timelineComponent * 0.15);
        return Math.Clamp(weighted, 0, 100);
    }

    private static double CalculateWinProbability(double score, Tender tender)
    {
        var baseProbability = score / 100.0;
        var industryBoost = !string.IsNullOrWhiteSpace(tender.Industry) ? 0.03 : 0;
        var final = Math.Clamp(baseProbability + industryBoost, 0, 1);
        return final;
    }

    private static string BuildJustification(Tender tender, double score, double winProbability, string deadlineStatus)
    {
        var latestRisk = tender.RiskAssessments?.OrderByDescending(r => r.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCompliance = tender.ComplianceAssessments?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();

        return $"Auto-evaluated score {score:F1} with win probability {(winProbability * 100):F1}%. Risk level: {latestRisk?.RiskLevel ?? "Unknown"}; Compliance score: {latestCompliance?.ComplianceScore:F1}; Deadline extraction status: {deadlineStatus}.";
    }

    private static List<ScoringFactor> BuildScoringFactors(Tender tender, Guid decisionId, string tenantId, string userId, string deadlineStatus)
    {
        var latestRisk = tender.RiskAssessments?.OrderByDescending(r => r.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCompliance = tender.ComplianceAssessments?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCost = tender.CostSheets?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();

        var riskScore = latestRisk == null ? 50 : Math.Max(0, 100 - latestRisk.OverallRiskScore);
        var complianceScore = latestCompliance == null ? 60 : latestCompliance.ComplianceScore;
        var costScore = latestCost == null ? 60 : 75;
        var hasExtractedDeadline = string.Equals(deadlineStatus, "Extracted", StringComparison.OrdinalIgnoreCase);
        var timelineDays = (tender.TenderDeadline - DateTime.UtcNow).TotalDays;
        var timelineScore = !hasExtractedDeadline
            ? 55
            : timelineDays < 7 ? 30 : timelineDays < 21 ? 60 : 85;

        return new List<ScoringFactor>
        {
            CreateScoringFactor(decisionId, tenantId, "Risk Profile", 0.35, riskScore, userId),
            CreateScoringFactor(decisionId, tenantId, "Compliance Readiness", 0.30, complianceScore, userId),
            CreateScoringFactor(decisionId, tenantId, "Cost Competitiveness", 0.20, costScore, userId),
            CreateScoringFactor(decisionId, tenantId, "Timeline Feasibility", 0.15, timelineScore, userId)
        };
    }

    private static ScoringFactor CreateScoringFactor(Guid decisionId, string tenantId, string factorName, double weight, double score, string userId)
    {
        return new ScoringFactor
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BidDecisionId = decisionId,
            FactorName = factorName,
            Weight = weight,
            Score = Math.Clamp(score, 0, 100),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };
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

    private static BidDecisionDto ToDto(BidDecision decision)
    {
        return new BidDecisionDto
        {
            Id = decision.Id,
            TenderId = decision.TenderId,
            Recommendation = decision.Recommendation,
            OverallScore = (decimal)decision.OverallScore,
            WinProbability = (decimal)decision.WinProbability,
            Justification = decision.Justification,
            Status = decision.DecisionDate.HasValue ? "Completed" : "Pending",
            CreatedAt = decision.CreatedAt,
            UpdatedAt = decision.UpdatedAt,
            CreatedBy = decision.CreatedBy,
            ScoringFactors = (decision.ScoringFactors ?? new List<ScoringFactor>())
                .Select(f => new ScoringFactorDto
                {
                    Factor = f.FactorName,
                    Score = (decimal)f.Score,
                    Weight = (decimal)f.Weight,
                    Notes = $"Weighted score: {(f.Score * f.Weight):F2}"
                })
                .ToList()
        };
    }
}
