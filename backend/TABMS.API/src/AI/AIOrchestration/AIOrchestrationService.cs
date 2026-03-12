using Azure.AI.OpenAI;
using Microsoft.FeatureManagement;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Shared.Models;

namespace TABMS.API.AI.AIOrchestration;

/// <summary>
/// Implementation of AIOrchestrator - Central hub for all AI calls.
/// CRITICAL: No module calls OpenAI directly. All requests funnel through this service.
/// Handles: prompt versioning, token tracking, security, observability.
/// </summary>
public class AIOrchestrationService : IAIOrchestrator
{
    private readonly OpenAIClient _openAiClient;
    private readonly IRepository<PromptVersion> _promptVersionRepository;
    private readonly IRepository<AIDecisionLog> _decisionLogRepository;
    private readonly IFeatureManager _featureManager;
    private readonly ILogger<AIOrchestrationService> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AISecurityService _securityService;
    private readonly IConfiguration _configuration;

    public AIOrchestrationService(
        OpenAIClient openAiClient,
        IRepository<PromptVersion> promptVersionRepository,
        IRepository<AIDecisionLog> decisionLogRepository,
        IFeatureManager featureManager,
        ILogger<AIOrchestrationService> logger,
        IHttpContextAccessor httpContextAccessor,
        AISecurityService securityService,
        IConfiguration configuration)
    {
        _openAiClient = openAiClient ?? throw new ArgumentNullException(nameof(openAiClient));
        _promptVersionRepository = promptVersionRepository ?? throw new ArgumentNullException(nameof(promptVersionRepository));
        _decisionLogRepository = decisionLogRepository ?? throw new ArgumentNullException(nameof(decisionLogRepository));
        _featureManager = featureManager ?? throw new ArgumentNullException(nameof(featureManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _securityService = securityService ?? throw new ArgumentNullException(nameof(securityService));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    /// <summary>
    /// Execute an AI request with all orchestration logic.
    /// </summary>
    public async Task<AIResponse> ExecuteAsync(
        AIRequest request,
        string currentTenantId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("AI orchestration request received. UseCase: {UseCase}, Model: {Model}",
            request.UseCase, request.Model);

        try
        {
            // 1. VALIDATION
            if (!IsRequestValid(request))
                return new AIResponse
                {
                    Content = string.Empty,
                    IsSuccess = false,
                    ErrorMessage = "Invalid request"
                };

            // 2. SECURITY CHECKS
            if (!_securityService.IsPromptSafe(request.Prompt))
            {
                _logger.LogWarning("Potential prompt injection detected in UseCase: {UseCase}", request.UseCase);
                return new AIResponse
                {
                    Content = string.Empty,
                    IsSuccess = false,
                    ErrorMessage = "Request failed security validation"
                };
            }

            // 3. FEATURE FLAG CHECK
            var featureEnabled = await _featureManager.IsEnabledAsync("AIOrchestration");
            if (!featureEnabled)
            {
                _logger.LogWarning("AIOrchestration feature is disabled for tenant: {TenantId}", currentTenantId);
                return new AIResponse
                {
                    Content = string.Empty,
                    IsSuccess = false,
                    ErrorMessage = "AI orchestration is currently disabled"
                };
            }

            // 4. GET ACTIVE PROMPT VERSION
            var prompt = await GetActivePromptAsync(request.UseCase, currentTenantId, cancellationToken)
                ?? request.Prompt; // Fallback to provided prompt

            // 5-6. EXECUTE AI REQUEST via Azure OpenAI
            var deploymentName = _configuration["OpenAI:DeploymentName"] ?? "gpt-4o-mini";
            _logger.LogInformation("Executing AI request via Azure OpenAI. Deployment: {Deployment}, MaxTokens: {MaxTokens}",
                deploymentName, request.MaxTokens);

            var (content, tokensUsed) = await CallAzureOpenAIAsync(
                deploymentName,
                prompt,
                request.MaxTokens ?? 3000,
                request.Temperature,
                request.UseCase,
                cancellationToken);

            // 7. SECURITY: DETECT & MASK PII
            var piiDetected = _securityService.DetectPII(content);
            if (piiDetected.Any())
            {
                _logger.LogWarning("PII detected in AI response. PII types: {PIITypes}",
                    string.Join(", ", piiDetected));
                content = _securityService.MaskPII(content);
            }

            // 8. BUILD RESPONSE
            var aiResponse = new AIResponse
            {
                Content = content,
                TokensUsed = tokensUsed,
                ConfidenceScore = CalculateConfidenceScore(content),
                IsSuccess = true
            };

            // 9. LOG DECISION (Audit trail)
            await LogDecisionAsync(
                new AIDecisionLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = currentTenantId,
                    UseCase = request.UseCase,
                    Prompt = prompt,
                    Response = content,
                    ConfidenceScore = aiResponse.ConfidenceScore,
                    TokensUsed = tokensUsed,
                    PromptVersion = 1, // TODO: Get from database
                    Model = request.Model,
                    Cost = CalculateCost(tokensUsed, request.Model),
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = GetCurrentUserId()
                },
                cancellationToken);

            _logger.LogInformation("AI request completed successfully. Tokens: {Tokens}, Confidence: {Confidence}",
                tokensUsed, aiResponse.ConfidenceScore);

            return aiResponse;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing AI orchestration for UseCase: {UseCase}", request.UseCase);
            return new AIResponse
            {
                Content = string.Empty,
                IsSuccess = false,
                ErrorMessage = $"AI execution failed: {ex.Message}"
            };
        }
    }

    public async Task<IEnumerable<PromptVersion>> GetPromptVersionsAsync(
        string useCase,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Fetching prompt versions for UseCase: {UseCase}", useCase);
        
        var versions = await _promptVersionRepository.FindAsync(
            pv => pv.Template != null && pv.Template.UseCase == useCase,
            cancellationToken);

        return versions;
    }

    public async Task SetActivePromptVersionAsync(
        string useCase,
        int version,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Setting active prompt version. UseCase: {UseCase}, Version: {Version}",
            useCase, version);

        // TODO: Implement version switching logic
        // 1. Find all versions for this use case
        // 2. Deactivate current
        // 3. Activate new version
        // 4. Log change

        await Task.CompletedTask;
    }

    public async Task LogDecisionAsync(
        AIDecisionLog decision,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _decisionLogRepository.AddAsync(decision, cancellationToken);
            await _decisionLogRepository.SaveAsync(cancellationToken);
            _logger.LogDebug("AI decision logged. UseCase: {UseCase}, TenantId: {TenantId}",
                decision.UseCase, decision.TenantId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging AI decision");
            // Don't throw - logging failure shouldn't break the response
        }
    }

    #region Private Methods

    private bool IsRequestValid(AIRequest request)
    {
        return !string.IsNullOrWhiteSpace(request.UseCase)
            && !string.IsNullOrWhiteSpace(request.Prompt)
            && request.Temperature >= 0 && request.Temperature <= 2
            && (request.MaxTokens == null || request.MaxTokens > 0);
    }

    /// <summary>
    /// Call Azure OpenAI API to generate content.
    /// </summary>
    private async Task<(string Content, int TokensUsed)> CallAzureOpenAIAsync(
        string deploymentName,
        string prompt,
        int maxTokens,
        double temperature,
        string useCase,
        CancellationToken cancellationToken)
    {
        try
        {
            // Truncate prompt if too long for context window (approx 120k chars for gpt-4o-mini)
            var truncatedPrompt = prompt.Length > 100000 ? prompt[..100000] : prompt;

            var systemMessage = useCase switch
            {
                "TenderDocumentSummary" => "You are an expert tender analyst. Produce a comprehensive 2-3 page summary of the tender document. Include: Purpose/Scope, Key Dates & Deadlines, Eligibility & Qualification Criteria, Technical/Commercial Requirements, Compliance/Legal Clauses, and Risks & Red Flags. Use clear professional language with structured sections.",
                "RiskAssessment" => "You are a risk assessment specialist. Analyze the tender for potential risks including compliance issues, financial risks, timeline risks, and resource constraints. Provide severity ratings and mitigation suggestions.",
                "ComplianceCheck" => "You are a compliance expert. Review the tender document for compliance requirements and identify any gaps or deviations from standard procurement practices.",
                _ => "You are an AI assistant helping with tender analysis."
            };

            var chatOptions = new ChatCompletionsOptions(deploymentName, new ChatRequestMessage[]
            {
                new ChatRequestSystemMessage(systemMessage),
                new ChatRequestUserMessage(truncatedPrompt)
            })
            {
                MaxTokens = maxTokens,
                Temperature = (float)temperature
            };

            _logger.LogDebug("Calling Azure OpenAI. Deployment: {Deployment}, PromptLength: {Length}, MaxTokens: {MaxTokens}",
                deploymentName, truncatedPrompt.Length, maxTokens);

            var response = await _openAiClient.GetChatCompletionsAsync(chatOptions, cancellationToken);

            var completion = response.Value;
            var content = completion.Choices.FirstOrDefault()?.Message?.Content ?? string.Empty;
            var tokensUsed = completion.Usage?.TotalTokens ?? (content.Length / 4);

            _logger.LogInformation("Azure OpenAI response received. TokensUsed: {Tokens}, ContentLength: {Length}",
                tokensUsed, content.Length);

            return (content, tokensUsed);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Azure OpenAI call failed for UseCase: {UseCase}. Falling back to compatibility mode.", useCase);
            
            // Fallback to compatibility mode on error
            var fallbackContent = BuildCompatibilityResponse(useCase, prompt);
            return (fallbackContent, fallbackContent.Length / 4);
        }
    }

    private static string BuildCompatibilityResponse(string useCase, string prompt)
    {
        if (!string.Equals(useCase, "TenderDocumentSummary", StringComparison.OrdinalIgnoreCase))
        {
            return $"[AI:{useCase}] {prompt}";
        }

        var compact = prompt
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        if (compact.Length > 12000)
        {
            compact = compact[..12000];
        }

        return compact;
    }

    private async Task<string?> GetActivePromptAsync(
        string useCase,
        string tenantId,
        CancellationToken cancellationToken)
    {
        try
        {
            var activeVersion = await _promptVersionRepository.FirstOrDefaultAsync(
                pv => pv.IsActive
                    && pv.Template != null
                    && pv.Template.UseCase == useCase
                    && pv.TenantId == tenantId,
                cancellationToken);

            return activeVersion?.PromptText;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error retrieving active prompt for UseCase: {UseCase}", useCase);
            return null;
        }
    }

    private double CalculateConfidenceScore(string content)
    {
        double confidence = 0.8; // Base confidence

        if (content.Length < 50)
            confidence -= 0.1; // Very short responses are less confident

        return Math.Clamp(confidence, 0, 1);
    }

    private double CalculateCost(int tokens, string model)
    {
        // GPT-4: $0.03 per 1K input tokens, $0.06 per 1K output tokens (approximate)
        // GPT-3.5: $0.0015 per 1K input tokens, $0.002 per 1K output tokens
        
        var costPerMillion = model.Contains("gpt-4") ? 0.03 : 0.0015;
        return (tokens / 1000.0) * costPerMillion;
    }

    private string GetCurrentUserId()
    {
        return _httpContextAccessor?.HttpContext?.User?.FindFirst("sub")?.Value ?? "system";
    }

    #endregion
}

/// <summary>
/// AI Security Service - Protection against injection, PII, etc.
/// </summary>
public class AISecurityService
{
    private readonly ILogger<AISecurityService> _logger;

    public AISecurityService(ILogger<AISecurityService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool IsPromptSafe(string userInput)
    {
        // Check for common injection attack patterns
        var injectionPatterns = new[]
        {
            "DROP TABLE", "DELETE FROM", "INSERT INTO", "UPDATE SET",
            "UNION SELECT", "'; DROP", "-- .", "; DROP", "/*", "*/",
            "xp_", "sp_", "EXECUTE", "EXEC"
        };

        var inputUpper = userInput.ToUpperInvariant();

        if (injectionPatterns.Any(p => inputUpper.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            _logger.LogWarning("Potential injection attack detected");
            return false;
        }

        return true;
    }

    public List<string> DetectPII(string text)
    {
        var detectedPII = new List<string>();

        // Email pattern
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}"))
            detectedPII.Add("Email");

        // Phone pattern
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\b\d{3}[-.]?\d{3}[-.]?\d{4}\b"))
            detectedPII.Add("Phone");

        // SSN pattern
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\b\d{3}-\d{2}-\d{4}\b"))
            detectedPII.Add("SSN");

        // Credit card pattern
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\b\d{4}[\s-]?\d{4}[\s-]?\d{4}[\s-]?\d{4}\b"))
            detectedPII.Add("CreditCard");

        return detectedPII;
    }

    public string MaskPII(string text)
    {
        // Mask emails
        text = System.Text.RegularExpressions.Regex.Replace(text,
            @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}",
            "[EMAIL_MASKED]");

        // Mask phone numbers
        text = System.Text.RegularExpressions.Regex.Replace(text,
            @"\b\d{3}[-.]?\d{3}[-.]?\d{4}\b",
            "[PHONE_MASKED]");

        // Mask SSN
        text = System.Text.RegularExpressions.Regex.Replace(text,
            @"\b\d{3}-\d{2}-\d{4}\b",
            "[SSN_MASKED]");

        return text;
    }
}
