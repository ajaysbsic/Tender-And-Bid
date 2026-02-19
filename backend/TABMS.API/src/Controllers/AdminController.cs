namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.AI.FeatureFlags;
using TABMS.API.AI.Observability;
using TABMS.API.AI.RuleEngine;
using TABMS.API.Shared.DTOs;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
[Produces("application/json")]
public class AdminController : ControllerBase
{
    private readonly IRuleEngineService _ruleEngineService;
    private readonly IFeatureToggleService _featureToggleService;
    private readonly IObservabilityService _observabilityService;
    private readonly IValidator<UpsertRuleRequest> _ruleValidator;
    private readonly IValidator<UpsertFeatureFlagRequest> _flagValidator;

    public AdminController(
        IRuleEngineService ruleEngineService,
        IFeatureToggleService featureToggleService,
        IObservabilityService observabilityService,
        IValidator<UpsertRuleRequest> ruleValidator,
        IValidator<UpsertFeatureFlagRequest> flagValidator)
    {
        _ruleEngineService = ruleEngineService;
        _featureToggleService = featureToggleService;
        _observabilityService = observabilityService;
        _ruleValidator = ruleValidator;
        _flagValidator = flagValidator;
    }

    [HttpGet("rules")]
    public async Task<IActionResult> GetRules([FromQuery] string? ruleSet, CancellationToken cancellationToken)
    {
        var rules = await _ruleEngineService.GetRulesAsync(ruleSet, cancellationToken);
        return Ok(rules);
    }

    [HttpPost("rules")]
    public async Task<IActionResult> UpsertRule([FromBody] UpsertRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await _ruleValidator.ValidateAsync(request, cancellationToken);
        if (!result.IsValid)
        {
            throw new AppValidationException(result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var rule = await _ruleEngineService.UpsertRuleAsync(request, tenantId, userId, cancellationToken);
        await _observabilityService.LogAuditAsync(tenantId, "RuleUpserted", userId, "RuleDefinition", rule.Id.ToString(), $"Rule {rule.RuleId} updated", cancellationToken);

        return Ok(rule);
    }

    [HttpPatch("rules/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleRule([FromRoute] Guid id, [FromQuery] bool isActive, CancellationToken cancellationToken)
    {
        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";
        var updated = await _ruleEngineService.ToggleRuleAsync(id, isActive, tenantId, userId, cancellationToken);

        if (!updated)
        {
            return NotFound();
        }

        await _observabilityService.LogAuditAsync(tenantId, "RuleToggled", userId, "RuleDefinition", id.ToString(), $"Rule active={isActive}", cancellationToken);
        return NoContent();
    }

    [HttpGet("feature-flags")]
    public async Task<IActionResult> GetFeatureFlags(CancellationToken cancellationToken)
    {
        var flags = await _featureToggleService.GetFlagsAsync(cancellationToken);
        return Ok(flags);
    }

    [HttpPost("feature-flags")]
    public async Task<IActionResult> UpsertFeatureFlag([FromBody] UpsertFeatureFlagRequest request, CancellationToken cancellationToken)
    {
        var result = await _flagValidator.ValidateAsync(request, cancellationToken);
        if (!result.IsValid)
        {
            throw new AppValidationException(result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var flag = await _featureToggleService.UpsertFlagAsync(request, tenantId, userId, cancellationToken);
        await _observabilityService.LogAuditAsync(tenantId, "FeatureFlagUpserted", userId, "FeatureFlag", flag.Id.ToString(), $"Flag {flag.FeatureName} updated", cancellationToken);

        return Ok(flag);
    }

    [HttpGet("audit")]
    public async Task<IActionResult> GetAudit([FromQuery] int take = 100, CancellationToken cancellationToken = default)
    {
        var logs = await _observabilityService.GetAuditLogsAsync(take, cancellationToken);
        return Ok(logs);
    }

    [HttpGet("ai-decisions")]
    public async Task<IActionResult> GetAIDecisions([FromQuery] int take = 100, CancellationToken cancellationToken = default)
    {
        var logs = await _observabilityService.GetAIDecisionLogsAsync(take, cancellationToken);
        return Ok(logs);
    }
}
