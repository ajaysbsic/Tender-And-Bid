namespace TABMS.API.Modules.TenderAnalysis.Services;

using System.Globalization;
using System.Text.Json;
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
    /// <summary>
    /// Manually regenerate summary for the latest parsed document of a tender.
    /// </summary>
    Task<TenderAnalysisDto?> RegenerateSummaryAsync(Guid tenderId, CancellationToken cancellationToken = default);
}

public class AnalysisWorkflowService : IAnalysisWorkflowService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IDocumentParsingService _documentParsingService;
    private readonly ITenderAnalysisService _tenderAnalysisService;
    private readonly ITenderSummaryService _tenderSummaryService;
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
        ITenderSummaryService tenderSummaryService,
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
        _tenderSummaryService = tenderSummaryService;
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
            // generate or refresh detailed summary as part of analysis workflow
            await _tenderSummaryService.GenerateSummaryAsync(latestDoc.Id, cancellationToken);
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

        var analysisMetadata = await GetAnalysisMetadataAsync(tenderId, cancellationToken);

        return new TenderAnalysisDto
        {
            Id = analysis.Id,
            TenderId = analysis.TenderId,
            ScopeSummary = analysis.ScopeSummary,
            DetailedSummary = analysis.DetailedSummary,
            SummaryGeneratedAt = analysis.SummaryGeneratedAt,
            EstimatedValue = analysis.EstimatedValue,
            FitScore = (decimal)analysis.FitScore,
            FitAssessment = analysis.FitAssessment,
            DeadlineExtractionStatus = analysisMetadata.DeadlineStatus,
            ExtractedTenderDeadline = analysisMetadata.ExtractedDeadline,
            ExtractedDeadlineConfidence = analysisMetadata.ExtractedDeadlineConfidence,
            ExtractionQualityScore = analysisMetadata.ExtractionQualityScore,
            ExtractionQualityBand = analysisMetadata.ExtractionQualityBand,
            CategorySummaries = analysisMetadata.CategorySummaries,
            CompletedAt = analysis.CompletedAt,
            CreatedAt = analysis.CreatedAt,
            UpdatedAt = analysis.UpdatedAt,
            CreatedBy = analysis.CreatedBy
        };
    }

    public async Task<TenderAnalysisDto?> RegenerateSummaryAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        // find latest parsed document for tender
        var latestDoc = await _dbContext.Documents
            .Where(d => d.TenderId == tenderId && d.Status == "Parsed" && !d.IsDeleted)
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestDoc == null)
        {
            return null;
        }

        var analysis = await _tenderSummaryService.GenerateSummaryAsync(latestDoc.Id, cancellationToken);
        var analysisMetadata = await GetAnalysisMetadataAsync(tenderId, cancellationToken);
        return new TenderAnalysisDto
        {
            Id = analysis.Id,
            TenderId = analysis.TenderId,
            ScopeSummary = analysis.ScopeSummary,
            DetailedSummary = analysis.DetailedSummary,
            SummaryGeneratedAt = analysis.SummaryGeneratedAt,
            EstimatedValue = analysis.EstimatedValue,
            FitScore = (decimal)analysis.FitScore,
            FitAssessment = analysis.FitAssessment,
            DeadlineExtractionStatus = analysisMetadata.DeadlineStatus,
            ExtractedTenderDeadline = analysisMetadata.ExtractedDeadline,
            ExtractedDeadlineConfidence = analysisMetadata.ExtractedDeadlineConfidence,
            ExtractionQualityScore = analysisMetadata.ExtractionQualityScore,
            ExtractionQualityBand = analysisMetadata.ExtractionQualityBand,
            CategorySummaries = analysisMetadata.CategorySummaries,
            CompletedAt = analysis.CompletedAt,
            CreatedAt = analysis.CreatedAt,
            UpdatedAt = analysis.UpdatedAt,
            CreatedBy = analysis.CreatedBy
        };
    }

    private async Task<(string DeadlineStatus, DateTime? ExtractedDeadline, decimal? ExtractedDeadlineConfidence, decimal? ExtractionQualityScore, string ExtractionQualityBand, List<TenderCategorySummaryDto> CategorySummaries)> GetAnalysisMetadataAsync(Guid tenderId, CancellationToken cancellationToken)
    {
        var latestParsedDocId = await _dbContext.Documents
            .Where(d => d.TenderId == tenderId && d.Status == "Parsed" && !d.IsDeleted)
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .Select(d => d.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestParsedDocId == Guid.Empty)
        {
            return ("NotFound", null, 0m, 0m, "Low", new List<TenderCategorySummaryDto>());
        }

        var metadata = await _dbContext.DocumentMetadata
            .Where(m => m.DocumentId == latestParsedDocId && !m.IsDeleted)
            .ToListAsync(cancellationToken);

        var status = metadata.FirstOrDefault(m => m.Key == "DeadlineExtractionStatus")?.Value ?? "NotFound";
        var rawDeadline = metadata.FirstOrDefault(m => m.Key == "ExtractedTenderDeadlineUtc")?.Value;
        var rawConfidence = metadata.FirstOrDefault(m => m.Key == "ExtractedDeadlineConfidence")?.Value;
        var rawExtractionQuality = metadata.FirstOrDefault(m => m.Key == "ExtractionQualityScore")?.Value;
        var extractionQualityBand = metadata.FirstOrDefault(m => m.Key == "ExtractionQualityBand")?.Value ?? "Low";
        var rawCategoryJson = metadata.FirstOrDefault(m => m.Key == "CategorySummariesJson")?.Value;

        DateTime? parsedDeadline = null;
        if (!string.IsNullOrWhiteSpace(rawDeadline)
            && DateTime.TryParse(rawDeadline, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var deadline))
        {
            parsedDeadline = DateTime.SpecifyKind(deadline, DateTimeKind.Utc);
        }

        decimal? confidence = 0m;
        if (!string.IsNullOrWhiteSpace(rawConfidence)
            && decimal.TryParse(rawConfidence, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedConfidence))
        {
            confidence = parsedConfidence;
        }

        decimal? extractionQualityScore = 0m;
        if (!string.IsNullOrWhiteSpace(rawExtractionQuality)
            && decimal.TryParse(rawExtractionQuality, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedExtractionQuality))
        {
            extractionQualityScore = parsedExtractionQuality;
        }

        List<TenderCategorySummaryDto> categories = new();
        if (!string.IsNullOrWhiteSpace(rawCategoryJson))
        {
            try
            {
                categories = JsonSerializer.Deserialize<List<TenderCategorySummaryDto>>(rawCategoryJson) ?? new();
            }
            catch
            {
                categories = new();
            }
        }

        return (status, parsedDeadline, confidence, extractionQualityScore, extractionQualityBand, categories);
    }
}
