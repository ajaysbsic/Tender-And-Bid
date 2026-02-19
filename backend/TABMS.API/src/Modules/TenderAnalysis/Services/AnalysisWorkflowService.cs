namespace TABMS.API.Modules.TenderAnalysis.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Modules.ComplianceEngine.Services;
using TABMS.API.Modules.CostEstimation.Services;
using TABMS.API.Modules.DecisionEngine.Services;
using TABMS.API.Modules.DocumentIntelligence.Services;
using TABMS.API.Modules.FeasibilityTracker.Services;
using TABMS.API.Modules.Intelligence.Services;
using TABMS.API.Modules.RiskEngine.Services;
using TABMS.API.Shared.DTOs;

public interface IAnalysisWorkflowService
{
    Task<FullAnalysisRunResponse> RunFullAnalysisAsync(Guid tenderId, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<TenderAnalysisDto?> GetLatestAnalysisAsync(Guid tenderId, CancellationToken cancellationToken = default);
}

public class AnalysisWorkflowService : IAnalysisWorkflowService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IDocumentParsingService _documentParsingService;
    private readonly ITenderAnalysisService _tenderAnalysisService;
    private readonly IComplianceAssessmentService _complianceAssessmentService;
    private readonly IRiskAssessmentService _riskAssessmentService;
    private readonly ICostEstimationService _costEstimationService;
    private readonly IBidDecisionService _bidDecisionService;
    private readonly IFeasibilityTrackerService _feasibilityTrackerService;
    private readonly IIntelligenceService _intelligenceService;
    private readonly ILogger<AnalysisWorkflowService> _logger;

    public AnalysisWorkflowService(
        TabmsDbContext dbContext,
        IDocumentParsingService documentParsingService,
        ITenderAnalysisService tenderAnalysisService,
        IComplianceAssessmentService complianceAssessmentService,
        IRiskAssessmentService riskAssessmentService,
        ICostEstimationService costEstimationService,
        IBidDecisionService bidDecisionService,
        IFeasibilityTrackerService feasibilityTrackerService,
        IIntelligenceService intelligenceService,
        ILogger<AnalysisWorkflowService> logger)
    {
        _dbContext = dbContext;
        _documentParsingService = documentParsingService;
        _tenderAnalysisService = tenderAnalysisService;
        _complianceAssessmentService = complianceAssessmentService;
        _riskAssessmentService = riskAssessmentService;
        _costEstimationService = costEstimationService;
        _bidDecisionService = bidDecisionService;
        _feasibilityTrackerService = feasibilityTrackerService;
        _intelligenceService = intelligenceService;
        _logger = logger;
    }

    public async Task<FullAnalysisRunResponse> RunFullAnalysisAsync(Guid tenderId, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.Documents)
            .FirstOrDefaultAsync(t => t.Id == tenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {tenderId} not found");

        var parsedAny = false;
        foreach (var doc in tender.Documents.Where(d => d.Status != "Parsed" && !string.IsNullOrWhiteSpace(d.BlobPath)))
        {
            try
            {
                await _documentParsingService.ParseDocumentAsync(doc.Id, cancellationToken);
                parsedAny = true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Document parse skipped/failure for DocumentId={DocumentId}", doc.Id);
            }
        }

        var latestDoc = await _dbContext.Documents
            .Where(d => d.TenderId == tenderId && d.Status == "Parsed" && !d.IsDeleted)
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var analyzed = false;
        if (latestDoc != null)
        {
            await _tenderAnalysisService.AnalyzeDocumentAsync(latestDoc.Id, cancellationToken);
            analyzed = true;
        }

        var compliance = await _complianceAssessmentService.AssessAsync(
            new AssessComplianceRequest { TenderId = tenderId, RuleSet = "DEFAULT" },
            tenantId,
            userId,
            cancellationToken);

        var risk = await _riskAssessmentService.AssessAsync(
            new AssessRiskRequest { TenderId = tenderId },
            tenantId,
            userId,
            cancellationToken);

        var cost = await _costEstimationService.EstimateAsync(
            new EstimateCostRequest { TenderId = tenderId, PricingStrategy = "Standard" },
            tenantId,
            userId,
            cancellationToken);

        var decision = await _bidDecisionService.GenerateRecommendationAsync(tenderId, tenantId, userId, cancellationToken);
        var feasibility = await _feasibilityTrackerService.AssessAsync(new AssessFeasibilityRequest { TenderId = tenderId }, cancellationToken);
        var intelligence = await _intelligenceService.GetInsightsAsync(tenderId, 5, cancellationToken);

        return new FullAnalysisRunResponse
        {
            TenderId = tenderId,
            DocumentsParsed = parsedAny || latestDoc != null,
            TenderAnalyzed = analyzed,
            ComplianceAssessed = true,
            RiskAssessed = true,
            CostEstimated = true,
            DecisionGenerated = true,
            FeasibilityAssessed = true,
            IntelligenceRefreshed = true,
            ComplianceScore = compliance.ComplianceScore,
            RiskScore = risk.OverallRiskScore,
            ProposedBidPrice = cost.ProposedBidPrice,
            Recommendation = decision.Recommendation,
            FeasibilityScore = feasibility.OverallFeasibilityScore,
            SimilarTenderCount = intelligence.SimilarTenderCount
        };
    }

    public async Task<TenderAnalysisDto?> GetLatestAnalysisAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        var analysis = await _dbContext.TenderAnalyses
            .Where(a => a.TenderId == tenderId && !a.IsDeleted)
            .OrderByDescending(a => a.CompletedAt ?? a.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (analysis == null)
        {
            return null;
        }

        return new TenderAnalysisDto
        {
            Id = analysis.Id,
            TenderId = analysis.TenderId,
            ScopeSummary = analysis.ScopeSummary,
            EstimatedValue = analysis.EstimatedValue,
            FitScore = (decimal)analysis.FitScore,
            FitAssessment = analysis.FitAssessment,
            CompletedAt = analysis.CompletedAt,
            CreatedAt = analysis.CreatedAt,
            UpdatedAt = analysis.UpdatedAt,
            CreatedBy = analysis.CreatedBy
        };
    }
}
