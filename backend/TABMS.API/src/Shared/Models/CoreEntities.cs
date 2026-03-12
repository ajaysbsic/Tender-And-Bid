namespace TABMS.API.Shared.Models;

/// <summary>
/// Base entity for all domain models.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}

/// <summary>
/// Multi-tenant entity base (adds TenantId for row-level security).
/// </summary>
public abstract class TenantEntity : BaseEntity
{
    public required string TenantId { get; set; }
}

/// <summary>
/// Core Tender entity.
/// </summary>
public class Tender : TenantEntity
{
    public required string ProjectName { get; set; }
    public string? Description { get; set; }
    public decimal? EstimatedBudget { get; set; }
    public DateTime TenderDeadline { get; set; }
    public DateTime? InternalDecisionDeadline { get; set; }
    public string Status { get; set; } = "New"; // New, Analyzing, BidDecided, Submitted, Closed, Won, Lost
    public string? Industry { get; set; }
    public string? CountryCode { get; set; } // LOTAM support
    
    // Navigation
    public ICollection<Document> Documents { get; set; } = [];
    public ICollection<TenderAnalysis>? Analyses { get; set; }
    public ICollection<ComplianceAssessment>? ComplianceAssessments { get; set; }
    public ICollection<CostSheet>? CostSheets { get; set; }
    public ICollection<RiskAssessment>? RiskAssessments { get; set; }
    public ICollection<BidDecision>? BidDecisions { get; set; }
}

/// <summary>
/// Document uploaded for tender analysis.
/// </summary>
public class Document : TenantEntity
{
    public required Guid TenderId { get; set; }
    public required string FileName { get; set; }
    public string? FileType { get; set; } // pdf, docx, xlsx
    public long FileSizeBytes { get; set; }
    public string? BlobPath { get; set; } // Azure Blob Storage path
    public string Status { get; set; } = "Pending"; // Pending, Parsing, Parsed, Failed
    public string? ErrorMessage { get; set; }
    public int PageCount { get; set; }
    public string? ExtractedText { get; set; } // Full extracted text
    
    // Navigation
    public Tender? Tender { get; set; }
    public ICollection<Clause> Clauses { get; set; } = [];
    public ICollection<DocumentMetadata>? Metadata { get; set; }
}

/// <summary>
/// Individual clause extracted from document.
/// </summary>
public class Clause : TenantEntity
{
    public required Guid DocumentId { get; set; }
    public required string ClauseText { get; set; }
    public string Type { get; set; } = "General"; // Term, Condition, Requirement, Payment, Delivery, etc.
    public int PageNumber { get; set; }
    public double? Importance { get; set; } // 0-1, calculated importance
    public byte[]? Embedding { get; set; } // Phase 2: Vector embeddings for semantic search
    
    // Navigation
    public Document? Document { get; set; }
}

/// <summary>
/// Document metadata (extracted structured data).
/// </summary>
public class DocumentMetadata : TenantEntity
{
    public required Guid DocumentId { get; set; }
    public string Key { get; set; } = string.Empty; // e.g., "ProjectValue", "Deadline", "Scope"
    public string Value { get; set; } = string.Empty;
    
    // Navigation
    public Document? Document { get; set; }
}

/// <summary>
/// Tender analysis result.
/// </summary>
public class TenderAnalysis : TenantEntity
{
    public required Guid TenderId { get; set; }
    public string? ScopeSummary { get; set; }
    // Detailed narrative summary produced by AI (2–3 pages). Stored as plain text.
    public string? DetailedSummary { get; set; }
    public DateTime? SummaryGeneratedAt { get; set; }
    public decimal? EstimatedValue { get; set; }
    public double FitScore { get; set; } // 0-100
    public string? FitAssessment { get; set; } // High, Medium, Low
    public DateTime? CompletedAt { get; set; }
    
    // Navigation
    public Tender? Tender { get; set; }
}

/// <summary>
/// Compliance assessment result.
/// </summary>
public class ComplianceAssessment : TenantEntity
{
    public required Guid TenderId { get; set; }
    public string? RuleSet { get; set; } // e.g., "EU_COMPLIANCE", "ISO_27001"
    public double ComplianceScore { get; set; } // 0-100
    public bool IsCompliant { get; set; }
    public int DeviationCount { get; set; }
    public DateTime? CompletedAt { get; set; }
    
    // Navigation
    public Tender? Tender { get; set; }
    public ICollection<Deviation>? Deviations { get; set; }
}

/// <summary>
/// Individual compliance deviation.
/// </summary>
public class Deviation : TenantEntity
{
    public required Guid ComplianceAssessmentId { get; set; }
    public required string RuleId { get; set; }
    public required string Description { get; set; }
    public string Severity { get; set; } = "Medium"; // Critical, High, Medium, Low
    public decimal CostImpact { get; set; }
    public string? MitigationPath { get; set; }
    
    // Navigation
    public ComplianceAssessment? Assessment { get; set; }
}

/// <summary>
/// Cost estimation sheet.
/// </summary>
public class CostSheet : TenantEntity
{
    public required Guid TenderId { get; set; }
    public decimal ProjectCost { get; set; }
    public decimal ProposedBidPrice { get; set; }
    public decimal ProposedMargin { get; set; }
    public double MarginPercentage { get; set; }
    public string PricingStrategy { get; set; } = "Standard"; // Standard, Aggressive, Premium
    public DateTime? CompletedAt { get; set; }
    
    // Navigation
    public Tender? Tender { get; set; }
    public ICollection<CostBreakdown>? Breakdowns { get; set; }
}

/// <summary>
/// Cost breakdown line item.
/// </summary>
public class CostBreakdown : TenantEntity
{
    public required Guid CostSheetId { get; set; }
    public required string Category { get; set; } // Materials, Labor, Logistics, Overhead, Contingency
    public decimal Amount { get; set; }
    public double Percentage { get; set; }
    public string? Justification { get; set; }
    
    // Navigation
    public CostSheet? CostSheet { get; set; }
}

/// <summary>
/// Risk assessment result.
/// </summary>
public class RiskAssessment : TenantEntity
{
    public required Guid TenderId { get; set; }
    public double OverallRiskScore { get; set; } // 0-100
    public string RiskLevel { get; set; } = "Medium"; // Low, Medium, High, Critical
    public int IdentifiedRiskCount { get; set; }
    public DateTime? CompletedAt { get; set; }
    
    // Navigation
    public Tender? Tender { get; set; }
    public ICollection<RiskFactor>? RiskFactors { get; set; }
    public ICollection<MitigationAction>? MitigationActions { get; set; }
}

/// <summary>
/// Individual risk factor.
/// </summary>
public class RiskFactor : TenantEntity
{
    public required Guid RiskAssessmentId { get; set; }
    public required string Category { get; set; } // Technical, Financial, Commercial, Legal, Operational
    public required string Description { get; set; }
    public double ImpactScore { get; set; } // 0-10
    public double ProbabilityScore { get; set; } // 0-1
    public double ExposureScore => ImpactScore * ProbabilityScore;
    
    // Navigation
    public RiskAssessment? Assessment { get; set; }
}

/// <summary>
/// Mitigation action for risk.
/// </summary>
public class MitigationAction : TenantEntity
{
    public required Guid RiskAssessmentId { get; set; }
    public required string RiskId { get; set; }
    public required string ActionDescription { get; set; }
    public string? Owner { get; set; }
    public DateTime? DueDate { get; set; }
    public string Status { get; set; } = "Not Started"; // Not Started, In Progress, Completed
    
    // Navigation
    public RiskAssessment? Assessment { get; set; }
}

/// <summary>
/// Bid decision and recommendation.
/// </summary>
public class BidDecision : TenantEntity
{
    public required Guid TenderId { get; set; }
    public string Recommendation { get; set; } = "No Bid"; // Bid, No Bid, Hold
    public double OverallScore { get; set; } // 0-100
    public double WinProbability { get; set; } // 0-1
    public string? Justification { get; set; }
    public DateTime? DecisionDate { get; set; }
    public string? DecidedBy { get; set; }
    
    // Navigation
    public Tender? Tender { get; set; }
    public ICollection<ScoringFactor>? ScoringFactors { get; set; }
}

/// <summary>
/// Individual factor in bid scoring.
/// </summary>
public class ScoringFactor : TenantEntity
{
    public required Guid BidDecisionId { get; set; }
    public required string FactorName { get; set; }
    public double Weight { get; set; } // 0-1
    public double Score { get; set; } // 0-100
    public double WeightedScore => Score * Weight;
    
    // Navigation
    public BidDecision? Decision { get; set; }
}

/// <summary>
/// Tender similarity match result.
/// </summary>
public class TenderSimilarity : TenantEntity
{
    public required Guid CurrentTenderId { get; set; }
    public required Guid HistoricalTenderId { get; set; }
    public double SimilarityScore { get; set; } // 0-1
    public string? HistoricalOutcome { get; set; } // Won, Lost
    public decimal? HistoricalBidPrice { get; set; }
    public double? HistoricalWinProbability { get; set; }
    
    // Navigation
    public Tender? CurrentTender { get; set; }
    public Tender? HistoricalTender { get; set; }
}

/// <summary>
/// Tender timeline milestones.
/// </summary>
public class Timeline : TenantEntity
{
    public required Guid TenderId { get; set; }
    public required string Milestone { get; set; }
    public DateTime ScheduledDate { get; set; }
    public DateTime? ActualDate { get; set; }
    public string Status { get; set; } = "Pending"; // Pending, Completed, Skipped, Overdue
    public int DaysToDeadline => (int)(ScheduledDate - DateTime.UtcNow).TotalDays;
    
    // Navigation
    public Tender? Tender { get; set; }
}
