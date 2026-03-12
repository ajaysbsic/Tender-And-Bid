namespace TABMS.API.Shared.DTOs;

using System.ComponentModel.DataAnnotations;

/// <summary>
/// Base DTO with common identifier and timestamp fields.
/// </summary>
public abstract class BaseDto
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
}

#region Tender DTOs

/// <summary>
/// DTO for creating a new tender.
/// </summary>
public class CreateTenderRequest
{
    [Required(ErrorMessage = "Project name is required")]
    [StringLength(255, MinimumLength = 5, ErrorMessage = "Project name must be between 5 and 255 characters")]
    public required string ProjectName { get; set; }

    [Range(1, double.MaxValue, ErrorMessage = "Budget must be greater than 0")]
    public decimal Budget { get; set; }

    public DateTime? TenderDeadline { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Industry is required")]
    public required string Industry { get; set; }

    [Required(ErrorMessage = "Country code is required")]
    [StringLength(2, MinimumLength = 2)]
    public required string CountryCode { get; set; }

    public string? Client { get; set; }
}

/// <summary>
/// DTO for updating a tender.
/// </summary>
public class UpdateTenderRequest
{
    public string? ProjectName { get; set; }
    public decimal? Budget { get; set; }
    public DateTime? TenderDeadline { get; set; }
    public string? Status { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// DTO for tender response (read/view).
/// </summary>
public class TenderDto : BaseDto
{
    public required string ProjectName { get; set; }
    public decimal Budget { get; set; }
    public DateTime TenderDeadline { get; set; }
    public string Status { get; set; } = "Draft";
    public string? Description { get; set; }
    public string Industry { get; set; }
    public string CountryCode { get; set; }
    public string? Client { get; set; }
    public int DocumentCount { get; set; }
    public decimal? ProposedBidPrice { get; set; }
    public string? BidRecommendation { get; set; }
}

#endregion

#region Document DTOs

/// <summary>
/// DTO for uploading a new document.
/// </summary>
public class UploadDocumentRequest
{
    [Required]
    public required Guid TenderId { get; set; }

    [Required]
    public required IFormFile File { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

/// <summary>
/// DTO for document response.
/// </summary>
public class DocumentDto : BaseDto
{
    public Guid TenderId { get; set; }
    public required string FileName { get; set; }
    public string Status { get; set; } = "Uploaded";
    public long FileSizeBytes { get; set; }
    public string? BlobPath { get; set; }
    public int? PageCount { get; set; }
    public string? FileType { get; set; }
    public int? ExtractedClauseCount { get; set; }
}

#endregion

#region Compliance DTOs

public class AssessComplianceRequest
{
    [Required]
    public required Guid TenderId { get; set; }

    [StringLength(100)]
    public string? RuleSet { get; set; } = "DEFAULT";
}

/// <summary>
/// DTO for compliance assessment response.
/// </summary>
public class ComplianceAssessmentDto : BaseDto
{
    public Guid TenderId { get; set; }
    public decimal ComplianceScore { get; set; }
    public bool IsCompliant { get; set; }
    public string Status { get; set; }
    public int DeviationCount { get; set; }
    public List<DeviationDto> Deviations { get; set; } = new();
}

/// <summary>
/// DTO for individual compliance deviation.
/// </summary>
public class DeviationDto
{
    public Guid Id { get; set; }
    public required string RuleId { get; set; }
    public required string Description { get; set; }
    public string Severity { get; set; } = "Medium"; // "High", "Medium", "Low"
    public decimal CostImpact { get; set; }
    public string? MitigationPath { get; set; }
}

#endregion

#region Cost DTOs

/// <summary>
/// DTO for cost estimation request.
/// </summary>
public class EstimateCostRequest
{
    [Required]
    public required Guid TenderId { get; set; }

    public string? PricingStrategy { get; set; } = "Standard";

    [Range(0, 100)]
    public decimal? MarginPercentage { get; set; }
}

/// <summary>
/// DTO for cost sheet response.
/// </summary>
public class CostSheetDto : BaseDto
{
    public Guid TenderId { get; set; }
    public decimal ProjectCost { get; set; }
    public decimal ProposedBidPrice { get; set; }
    public decimal ProposedMargin { get; set; }
    public decimal MarginPercentage { get; set; }
    public string Status { get; set; } = "Draft";
    public string? PricingStrategy { get; set; }
    public List<CostBreakdownDto> Breakdowns { get; set; } = new();
}

/// <summary>
/// DTO for cost breakdown line item.
/// </summary>
public class CostBreakdownDto
{
    public Guid Id { get; set; }
    public required string Category { get; set; }
    public required string Description { get; set; }
    public decimal Amount { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

#endregion

#region Risk DTOs

public class AssessRiskRequest
{
    [Required]
    public required Guid TenderId { get; set; }
}

/// <summary>
/// DTO for risk assessment response.
/// </summary>
public class RiskAssessmentDto : BaseDto
{
    public Guid TenderId { get; set; }
    public decimal OverallRiskScore { get; set; }
    public string RiskLevel { get; set; } = "Medium"; // "Critical", "High", "Medium", "Low"
    public int IdentifiedRiskCount { get; set; }
    public string Status { get; set; } = "Pending";
    public List<RiskFactorDto> RiskFactors { get; set; } = new();
}

/// <summary>
/// DTO for individual risk factor.
/// </summary>
public class RiskFactorDto
{
    public Guid Id { get; set; }
    public required string RiskType { get; set; }
    public required string Description { get; set; }
    public decimal LikelihoodScore { get; set; } // 0-1
    public decimal ImpactScore { get; set; } // 0-1
    public decimal RiskScore { get; set; } // Likelihood * Impact
    public List<MitigationActionDto> MitigationActions { get; set; } = new();
}

/// <summary>
/// DTO for risk mitigation action.
/// </summary>
public class MitigationActionDto
{
    public Guid Id { get; set; }
    public required string Action { get; set; }
    public string Owner { get; set; } = "TBD";
    public DateTime? DueDate { get; set; }
    public string Status { get; set; } = "Not Started";
}

#endregion

#region Decision DTOs

/// <summary>
/// DTO for bid decision request.
/// </summary>
public class MakeBidDecisionRequest
{
    [Required]
    public required Guid TenderId { get; set; }

    [Required]
    public required string Recommendation { get; set; } // "Bid", "No Bid", "Hold"

    [StringLength(1000)]
    public string? Justification { get; set; }
}

/// <summary>
/// DTO for bid decision response.
/// </summary>
public class BidDecisionDto : BaseDto
{
    public Guid TenderId { get; set; }
    public required string Recommendation { get; set; }
    public decimal OverallScore { get; set; }
    public decimal WinProbability { get; set; }
    public string? Justification { get; set; }
    public string Status { get; set; } = "Pending";
    public List<ScoringFactorDto> ScoringFactors { get; set; } = new();
}

/// <summary>
/// DTO for scoring factor in bid decision.
/// </summary>
public class ScoringFactorDto
{
    public required string Factor { get; set; }
    public decimal Score { get; set; } // 0-100
    public decimal Weight { get; set; } // 0-1 (percentage)
    public string? Notes { get; set; }
}

#endregion

#region Dashboard/Analytics DTOs

/// <summary>
/// DTO for dashboard summary showing key metrics.
/// </summary>
public class DashboardSummaryDto
{
    public int TotalTenders { get; set; }
    public int ActiveTenders { get; set; }
    public int PlannedBids { get; set; }
    public decimal AverageWinProbability { get; set; }
    public decimal TotalBidValue { get; set; }
    public List<TenderProgressDto> RecentTenders { get; set; } = new();
}

/// <summary>
/// DTO for tender progress indicator.
/// </summary>
public class TenderProgressDto
{
    public Guid TenderId { get; set; }
    public required string ProjectName { get; set; }
    public int CompletionPercentage { get; set; }
    public string CurrentStage { get; set; }
    public DateTime TenderDeadline { get; set; }
    public int DaysRemaining { get; set; }
    public string? BidRecommendation { get; set; }
}

#endregion

#region Timeline DTOs

public class CreateTimelineMilestoneRequest
{
    [Required]
    public required Guid TenderId { get; set; }

    [Required]
    [StringLength(255)]
    public required string Milestone { get; set; }

    [Required]
    public DateTime ScheduledDate { get; set; }
}

public class UpdateTimelineMilestoneRequest
{
    [StringLength(255)]
    public string? Milestone { get; set; }

    public DateTime? ScheduledDate { get; set; }

    public DateTime? ActualDate { get; set; }

    [StringLength(50)]
    public string? Status { get; set; }
}

public class TimelineMilestoneDto : BaseDto
{
    public Guid TenderId { get; set; }
    public required string Milestone { get; set; }
    public DateTime ScheduledDate { get; set; }
    public DateTime? ActualDate { get; set; }
    public string Status { get; set; } = "Pending";
    public int DaysToDeadline { get; set; }
}

#endregion

#region Intelligence DTOs

public class AnalyzeLotamRequest
{
    [Required]
    public required IFormFile TenderDocument { get; set; }

    [Required]
    public required IFormFile LotamDocument { get; set; }

    [Range(1, 10)]
    public int TopWinners { get; set; } = 5;
}

public class LotamWinnerDto
{
    public string CompanyName { get; set; } = string.Empty;
    public int WonTenderCount { get; set; }
    public string PrimaryIndustry { get; set; } = string.Empty;
}

public class LotamCompanyEligibilityDto
{
    public string CompanyName { get; set; } = string.Empty;
    public bool IsEligible { get; set; }
    public decimal MatchScore { get; set; }
    public List<string> MatchedRequirements { get; set; } = new();
    public List<string> MissingRequirements { get; set; } = new();
    public List<string> Reasons { get; set; } = new();
}

public class LotamExtractionSummaryDto
{
    public int ClauseCount { get; set; }
    public List<string> SourceTypes { get; set; } = new();
    public int TableRowCount { get; set; }
    public bool OcrHookTriggered { get; set; }
    public bool UsedFallback { get; set; }
    public decimal ExtractionQualityScore { get; set; }
    public string ExtractionQualityBand { get; set; } = "Low";
}

public class LotamComparisonResultDto
{
    public Guid TenderId { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public bool LotamApplied { get; set; }
    public bool IsEligible { get; set; }
    public string EligibilitySummary { get; set; } = string.Empty;
    public decimal RequirementMatchScore { get; set; }
    public decimal ConfidenceScore { get; set; }
    public List<string> KeyFactors { get; set; } = new();
    public List<string> IneligibilityReasons { get; set; } = new();
    public int EvaluatedCompanyCount { get; set; }
    public int EligibleCompanyCount { get; set; }
    public List<LotamCompanyEligibilityDto> CompanyEvaluations { get; set; } = new();
    public List<LotamCompanyEligibilityDto> EligibleCompanies { get; set; } = new();
    public List<LotamWinnerDto> TopWinningCompanies { get; set; } = new();
    public LotamExtractionSummaryDto TenderDocumentExtraction { get; set; } = new();
    public LotamExtractionSummaryDto LotamDocumentExtraction { get; set; } = new();
    public string? FallbackFlowMessage { get; set; }
}

public class SimilarTenderDto
{
    public Guid CurrentTenderId { get; set; }
    public Guid HistoricalTenderId { get; set; }
    public string HistoricalProjectName { get; set; } = string.Empty;
    public decimal SimilarityScore { get; set; }
    public string? HistoricalOutcome { get; set; }
    public decimal? HistoricalBidPrice { get; set; }
    public decimal? HistoricalWinProbability { get; set; }
}

public class TenderIntelligenceDto
{
    public Guid TenderId { get; set; }
    public int SimilarTenderCount { get; set; }
    public decimal AverageSimilarityScore { get; set; }
    public decimal? AverageHistoricalBidPrice { get; set; }
    public decimal? AverageHistoricalWinProbability { get; set; }
    public List<SimilarTenderDto> SimilarTenders { get; set; } = new();
}

#endregion

#region Standards Library DTOs

public class StandardReferenceDto
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Region { get; set; }
    public string Version { get; set; } = "Latest";
    public bool IsMandatory { get; set; }
}

public class StandardsSearchRequest
{
    public string? Query { get; set; }
    public string? Domain { get; set; }
    public string? Category { get; set; }
    public string? Region { get; set; }
    public bool? MandatoryOnly { get; set; }
}

#endregion

#region Feasibility Tracker DTOs

public class AssessFeasibilityRequest
{
    [Required]
    public required Guid TenderId { get; set; }
}

public class FeasibilityAssessmentDto
{
    public Guid TenderId { get; set; }
    public decimal TechnicalFeasibilityScore { get; set; }
    public decimal CommercialFeasibilityScore { get; set; }
    public decimal DeliveryFeasibilityScore { get; set; }
    public decimal OverallFeasibilityScore { get; set; }
    public bool IsFeasible { get; set; }
    public string Recommendation { get; set; } = "Review";
    public List<string> KeyConstraints { get; set; } = new();
    public List<string> KeyStrengths { get; set; } = new();
}

#endregion

#region Tender Analysis DTOs

public class TenderAnalysisDto : BaseDto
{
    public Guid TenderId { get; set; }
    public string? ScopeSummary { get; set; }
    /// <summary>
    /// Long‑form summary text produced by AI.
    /// </summary>
    public string? DetailedSummary { get; set; }
    public DateTime? SummaryGeneratedAt { get; set; }
    public decimal? EstimatedValue { get; set; }
    public decimal FitScore { get; set; }
    public string? FitAssessment { get; set; }
    public string DeadlineExtractionStatus { get; set; } = "NotFound";
    public DateTime? ExtractedTenderDeadline { get; set; }
    public decimal? ExtractedDeadlineConfidence { get; set; }
    public decimal? ExtractionQualityScore { get; set; }
    public string? ExtractionQualityBand { get; set; }
    public List<TenderCategorySummaryDto> CategorySummaries { get; set; } = new();
    public DateTime? CompletedAt { get; set; }
}

public class TenderCategorySummaryDto
{
    public string CategoryKey { get; set; } = string.Empty;
    public string CategoryTitle { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public decimal? Confidence { get; set; }
    public bool IsMandatoryCategory { get; set; }
}

public class FullAnalysisRunResponse
{
    public Guid TenderId { get; set; }
    public bool DocumentsParsed { get; set; }
    public bool TenderAnalyzed { get; set; }
    public bool ComplianceAssessed { get; set; }
    public bool RiskAssessed { get; set; }
    public bool CostEstimated { get; set; }
    public bool DecisionGenerated { get; set; }
    public bool FeasibilityAssessed { get; set; }
    public bool IntelligenceRefreshed { get; set; }
    public decimal? ComplianceScore { get; set; }
    public decimal? RiskScore { get; set; }
    public decimal? ProposedBidPrice { get; set; }
    public string? Recommendation { get; set; }
    public decimal? FeasibilityScore { get; set; }
    public int SimilarTenderCount { get; set; }
}

#endregion

#region Authentication DTOs

/// <summary>
/// DTO for login request.
/// </summary>
public class LoginRequest
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }

    [Required]
    [MinLength(8)]
    public required string Password { get; set; }

    [Required]
    public string? TenantId { get; set; }
}

/// <summary>
/// DTO for registration request.
/// </summary>
public class RegisterRequest
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }

    [Required]
    [MinLength(8)]
    public required string Password { get; set; }

    [Required]
    public required string FirstName { get; set; }

    [Required]
    public required string LastName { get; set; }

    [Required]
    public required string TenantId { get; set; }

    [Required]
    public string RoleName { get; set; } = "User";
}

/// <summary>
/// DTO for refresh token exchange request.
/// </summary>
public class RefreshTokenRequest
{
    [Required]
    public required string RefreshToken { get; set; }

    [Required]
    public required string TenantId { get; set; }
}

/// <summary>
/// DTO for logout/revoke request.
/// </summary>
public class LogoutRequest
{
    public string? RefreshToken { get; set; }
    public bool RevokeAllSessions { get; set; } = false;
}

/// <summary>
/// DTO for forgot password reset request.
/// </summary>
public class ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }

    [Required]
    public required string TenantId { get; set; }

    [Required]
    [MinLength(8)]
    public required string NewPassword { get; set; }
}

/// <summary>
/// DTO for authentication response with JWT token.
/// </summary>
public class AuthenticationResponse
{
    public required string AccessToken { get; set; }
    public required string RefreshToken { get; set; }
    public required UserDto User { get; set; }
}

/// <summary>
/// DTO for user information.
/// </summary>
public class UserDto : BaseDto
{
    public required string Email { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public List<string> Roles { get; set; } = new();
}

#endregion

#region Admin / AI Infrastructure DTOs

public class RuleDefinitionDto : BaseDto
{
    public required string RuleId { get; set; }
    public required string RuleSet { get; set; }
    public required string Description { get; set; }
    public required string RuleExpression { get; set; }
    public string Severity { get; set; } = "Medium";
    public string Applicability { get; set; } = "Mandatory";
    public decimal? CostImpact { get; set; }
    public bool IsActive { get; set; }
    public int Version { get; set; }
}

public class UpsertRuleRequest
{
    [Required]
    public required string RuleId { get; set; }

    [Required]
    public required string RuleSet { get; set; }

    [Required]
    public required string Description { get; set; }

    [Required]
    public required string RuleExpression { get; set; }

    public string Severity { get; set; } = "Medium";
    public string Applicability { get; set; } = "Mandatory";
    public decimal? CostImpact { get; set; }
    public bool IsActive { get; set; } = true;
}

public class FeatureFlagDto : BaseDto
{
    public required string FeatureName { get; set; }
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public string Rollout { get; set; } = "All";
    public int RolloutPercentage { get; set; }
    public List<string>? AllowedUsers { get; set; }
}

public class UpsertFeatureFlagRequest
{
    [Required]
    public required string FeatureName { get; set; }

    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public string Rollout { get; set; } = "All";
    public int RolloutPercentage { get; set; } = 100;
    public List<string>? AllowedUsers { get; set; }
}

public class AuditLogDto : BaseDto
{
    public required string EventType { get; set; }
    public string? UserId { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? ImpactedEntity { get; set; }
}

public class AIDecisionLogDto : BaseDto
{
    public required string UseCase { get; set; }
    public required string Prompt { get; set; }
    public required string Response { get; set; }
    public double ConfidenceScore { get; set; }
    public int TokensUsed { get; set; }
    public int PromptVersion { get; set; }
    public string? Model { get; set; }
    public string? FeedbackRating { get; set; }
    public double? Cost { get; set; }
}

public class JobTriggerResponse
{
    public required string JobId { get; set; }
    public Guid TenderId { get; set; }
    public string Status { get; set; } = "Queued";
}

#endregion
