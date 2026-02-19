namespace TABMS.API.AI.AIOrchestration;

using TABMS.API.Shared.Models;

/// <summary>
/// Fallback AI orchestrator used when OpenAI configuration is unavailable.
/// Keeps API startup healthy while returning explicit disabled responses.
/// </summary>
public class NoOpAIOrchestrator : IAIOrchestrator
{
    public Task<AIResponse> ExecuteAsync(AIRequest request, string currentTenantId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new AIResponse
        {
            Content = string.Empty,
            IsSuccess = false,
            ErrorMessage = "AI orchestration is unavailable: OpenAI configuration missing."
        });
    }

    public Task<IEnumerable<PromptVersion>> GetPromptVersionsAsync(string useCase, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Enumerable.Empty<PromptVersion>());
    }

    public Task SetActivePromptVersionAsync(string useCase, int version, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task LogDecisionAsync(AIDecisionLog decision, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
