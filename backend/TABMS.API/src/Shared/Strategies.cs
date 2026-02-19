namespace TABMS.API.Shared.Strategies;

/// <summary>
/// Strategy pattern for compliance rules - varies by country/region.
/// LOTAM-ready for Phase 2 abstraction.
/// </summary>
public interface IComplianceStrategy
{
    /// <summary>
    /// Evaluate tender against compliance matrix.
    /// </summary>
    Task<ComplianceEvaluationResult> EvaluateAsync(
        Guid tenderId,
        Dictionary<string, object> tenderMetadata,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get all compliance rules for a specific region/country.
    /// </summary>
    Task<List<ComplianceRule>> GetRulesAsync(
        string region,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Compliance evaluation result with deviations.
/// </summary>
public class ComplianceEvaluationResult
{
    public bool IsCompliant { get; set; }
    public List<ComplianceDeviation> Deviations { get; set; } = [];
    public double ComplianceScore { get; set; }
    public string? RecommendedActions { get; set; }
}

/// <summary>
/// Individual compliance deviation.
/// </summary>
public class ComplianceDeviation
{
    public required string RuleId { get; set; }
    public required string RuleDescription { get; set; }
    public required string Severity { get; set; } // "Critical", "High", "Medium", "Low"
    public decimal EstimatedCostImpact { get; set; }
    public string? MitigationPath { get; set; }
}

/// <summary>
/// Compliance rule definition (from database).
/// </summary>
public class ComplianceRule
{
    public required string Id { get; set; }
    public required string Description { get; set; }
    public required string Severity { get; set; }
    public required string Applicability { get; set; } // "Mandatory", "Conditional", "Best Practice"
    public Dictionary<string, object>? Parameters { get; set; }
}

/// <summary>
/// Strategy pattern for cost estimation/pricing - varies by product type.
/// </summary>
public interface IPricingStrategy
{
    /// <summary>
    /// Calculate cost estimate based on BOM and parameters.
    /// </summary>
    Task<CostEstimateResult> CalculateCostAsync(
        Guid tenderId,
        List<BOMItem> billOfMaterials,
        CostParameters parameters,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get available pricing models for a product type.
    /// </summary>
    Task<List<PricingModel>> GetAvailableModelsAsync(
        string productType,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Cost estimation result.
/// </summary>
public class CostEstimateResult
{
    public decimal ProjectCost { get; set; }
    public decimal ProposedBidPrice { get; set; }
    public decimal ProposedMargin { get; set; }
    public List<CostBreakdown> Breakdown { get; set; } = [];
    public List<string>? RiskFactors { get; set; }
    public decimal ScenarioVariance { get; set; } // +/- percentage deviation
}

/// <summary>
/// Individual cost line item.
/// </summary>
public class CostBreakdown
{
    public required string Category { get; set; } // "Materials", "Labor", "Logistics", etc.
    public decimal Amount { get; set; }
    public decimal Percentage { get; set; }
    public string? Justification { get; set; }
}

/// <summary>
/// Parameters for cost calculation.
/// </summary>
public class CostParameters
{
    public string? ProductType { get; set; }
    public string? DeliveryLocation { get; set; }
    public DateTime DeliveryDate { get; set; }
    public Dictionary<string, object>? CustomParameters { get; set; }
}

/// <summary>
/// BOM (Bill of Materials) item.
/// </summary>
public class BOMItem
{
    public required string ItemId { get; set; }
    public required string ItemName { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public string? Category { get; set; }
    public string? Supplier { get; set; }
    public int? LeadTimeDays { get; set; }
}

/// <summary>
/// Available pricing model.
/// </summary>
public class PricingModel
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public Dictionary<string, object>? Configuration { get; set; }
}

/// <summary>
/// Strategy pattern for risk scoring - varies by industry/criteria.
/// </summary>
public interface IRiskScoringStrategy
{
    /// <summary>
    /// Score the tender for risk factors.
    /// </summary>
    Task<RiskScoringResult> ScoreAsync(
        Guid tenderId,
        Dictionary<string, object> tenderData,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get risk scoring criteria.
    /// </summary>
    Task<List<RiskCriterion>> GetCriteriaAsync(
        string industryType,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Risk scoring result.
/// </summary>
public class RiskScoringResult
{
    public double OverallRiskScore { get; set; } // 0-100
    public List<RiskFactor> IdentifiedRisks { get; set; } = [];
    public List<MitigationAction> RecommendedActions { get; set; } = [];
    public string? RiskCategory { get; set; } // "Low", "Medium", "High", "Critical"
}

/// <summary>
/// Individual risk factor.
/// </summary>
public class RiskFactor
{
    public required string Category { get; set; } // "Technical", "Financial", "Commercial", etc.
    public required string Description { get; set; }
    public double Impact { get; set; } // 0-10
    public double Probability { get; set; } // 0-1
    public double ExposureScore => Impact * Probability;
}

/// <summary>
/// Mitigation action for a risk.
/// </summary>
public class MitigationAction
{
    public required string RiskId { get; set; }
    public required string Action { get; set; }
    public string? Owner { get; set; }
    public DateTime? DueDate { get; set; }
    public string? Status { get; set; } // "Not Started", "In Progress", "Completed"
}

/// <summary>
/// Risk scoring criterion.
/// </summary>
public class RiskCriterion
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Category { get; set; }
    public required string Description { get; set; }
    public int Weight { get; set; }
    public Dictionary<string, object>? Thresholds { get; set; }
}

/// <summary>
/// Strategy pattern for bid scoring/decision - varies by company strategy.
/// </summary>
public interface IBidScoringStrategy
{
    /// <summary>
    /// Score and recommend bid decision based on all factors.
    /// </summary>
    Task<BidScoringResult> ScoreAsync(
        Guid tenderId,
        BidScoringInput input,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Input for bid scoring.
/// </summary>
public class BidScoringInput
{
    public decimal ProjectCost { get; set; }
    public decimal ProposedBidPrice { get; set; }
    public double RiskScore { get; set; }
    public double ComplianceScore { get; set; }
    public double SimilarityScore { get; set; }
    public Dictionary<string, object>? AdditionalFactors { get; set; }
}

/// <summary>
/// Bid scoring result with recommendation.
/// </summary>
public class BidScoringResult
{
    public double OverallScore { get; set; } // 0-100
    public string Recommendation { get; set; } = "No Bid"; // "Bid", "No Bid", "Hold"
    public double WinProbability { get; set; } // 0-1
    public string? Justification { get; set; }
    public Dictionary<string, double>? ScoreBreakdown { get; set; }
}
