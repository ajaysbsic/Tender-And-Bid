namespace TABMS.API.AI.AIOrchestration;

using TABMS.API.Shared.Models;

/// <summary>
/// Central AI orchestration hub - NEVER call OpenAI directly from modules.
/// All AI requests go through this interface.
/// Handles prompt versioning, token tracking, security, and routing.
/// </summary>
public interface IAIOrchestrator
{
    /// <summary>
    /// Execute an AI request with versioning, token tracking, and security.
    /// </summary>
    Task<AIResponse> ExecuteAsync(
        AIRequest request,
        string currentTenantId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get available prompt versions for a specific use case.
    /// </summary>
    Task<IEnumerable<PromptVersion>> GetPromptVersionsAsync(
        string useCase,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Set the active prompt version (A/B testing, rollback).
    /// </summary>
    Task SetActivePromptVersionAsync(
        string useCase,
        int version,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Log AI decision with confidence score and audit trail.
    /// </summary>
    Task LogDecisionAsync(AIDecisionLog decision, CancellationToken cancellationToken = default);
}

/// <summary>
/// AI request envelope.
/// </summary>
public class AIRequest
{
    public required string UseCase { get; set; } // "TenderAnalysis", "RiskScoring", etc.
    public required string Prompt { get; set; }
    public Dictionary<string, object>? Parameters { get; set; }
    public int? MaxTokens { get; set; }
    public double Temperature { get; set; } = 0.7;
    public string Model { get; set; } = "gpt-4";
}

/// <summary>
/// AI response envelope.
/// </summary>
public class AIResponse
{
    public required string Content { get; set; }
    public double ConfidenceScore { get; set; }
    public int TokensUsed { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsSuccess { get; set; } = true;
    public Dictionary<string, object>? Metadata { get; set; }
}

