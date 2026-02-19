namespace TABMS.API.Shared.Models;

/// <summary>
/// User entity (system user across all tenants).
/// </summary>
public class User : BaseEntity
{
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    
    // Navigation
    public ICollection<UserRole> UserRoles { get; set; } = [];
}

/// <summary>
/// Role entity (tenant-specific roles).
/// </summary>
public class Role : TenantEntity
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    
    // Navigation
    public ICollection<Permission> Permissions { get; set; } = [];
}

/// <summary>
/// Permission entity (granular access control).
/// </summary>
public class Permission : TenantEntity
{
    public required Guid RoleId { get; set; }
    public required string Resource { get; set; } // e.g., "Tender", "Document", "BidDecision"
    public required string Action { get; set; } // e.g., "Create", "Read", "Update", "Delete"
    public bool IsGranted { get; set; } = true;
    
    // Navigation
    public Role? Role { get; set; }
}

/// <summary>
/// UserRole mapping entity (junction table).
/// </summary>
public class UserRole : TenantEntity
{
    public required Guid UserId { get; set; }
    public required Guid RoleId { get; set; }
    
    // Navigation
    public User? User { get; set; }
    public Role? Role { get; set; }
}

/// <summary>
/// Refresh token storage for JWT rotation.
/// </summary>
public class RefreshToken : TenantEntity
{
    public required Guid UserId { get; set; }
    public required string Token { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsRevoked { get; set; }

    // Navigation
    public User? User { get; set; }
}

/// <summary>
/// Audit log entry for compliance and tracking.
/// </summary>
public class AuditLog : TenantEntity
{
    public required string EventType { get; set; } // "TenderCreated", "DocumentParsed", "BidDecided"
    public string? UserId { get; set; }
    public string? EntityType { get; set; } // "Tender", "Document", "BidDecision"
    public string? EntityId { get; set; }
    public string? Details { get; set; } // JSON details of what changed
    public string? ImpactedEntity { get; set; }
}

/// <summary>
/// Prompt template for AI (versioned).
/// </summary>
public class PromptTemplate : TenantEntity
{
    public required string UseCase { get; set; } // "TenderAnalysis", "RiskScoring", "CostEstimation"
    public string? Description { get; set; }
    public int ActiveVersionNumber { get; set; } = 1;
    
    // Navigation
    public ICollection<PromptVersion> Versions { get; set; } = [];
}

/// <summary>
/// Versioned prompt (enabling A/B testing and rollback).
/// </summary>
public class PromptVersion : TenantEntity
{
    public required Guid TemplateId { get; set; }
    public int VersionNumber { get; set; }
    public required string PromptText { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public double? SuccessRate { get; set; } // Learned from feedback
    public int TimesUsed { get; set; }
    public DateTime? DeployedAt { get; set; }
    
    // Navigation
    public PromptTemplate? Template { get; set; }
}

/// <summary>
/// AI decision log for audit and learning.
/// </summary>
public class AIDecisionLog : TenantEntity
{
    public required string UseCase { get; set; }
    public required string Prompt { get; set; }
    public required string Response { get; set; }
    public double ConfidenceScore { get; set; }
    public int TokensUsed { get; set; }
    public int PromptVersion { get; set; }
    public string? Model { get; set; } = "gpt-4";
    public string? FeedbackRating { get; set; } // "Positive", "Negative", "Neutral"
    public string? FeedbackComment { get; set; }
    public double? Cost { get; set; } // Estimated cost for budget tracking
}

/// <summary>
/// Rule definition for configurable rule engine.
/// </summary>
public class RuleDefinition : TenantEntity
{
    public required string RuleId { get; set; }
    public required string RuleSet { get; set; } // e.g., "COMPLIANCE_EU", "RISK_OIL_GAS"
    public required string Description { get; set; }
    public required string RuleExpression { get; set; } // JSON-based or DSL
    public string Severity { get; set; } = "Medium"; // Critical, High, Medium, Low
    public string Applicability { get; set; } = "Mandatory"; // Mandatory, Conditional, Best Practice
    public decimal? CostImpact { get; set; }
    public bool IsActive { get; set; } = true;
    public int Version { get; set; } = 1;
    
    // Navigation
}

/// <summary>
/// Feature flag for gradual rollout and A/B testing.
/// </summary>
public class FeatureFlag : TenantEntity
{
    public required string FeatureName { get; set; }
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public string Rollout { get; set; } = "All"; // All, Percentage, UserList, Custom
    public int RolloutPercentage { get; set; } = 100; // 0-100 if Rollout="Percentage"
    public List<string>? AllowedUsers { get; set; } = [];
    public DateTime? ActivatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
}
